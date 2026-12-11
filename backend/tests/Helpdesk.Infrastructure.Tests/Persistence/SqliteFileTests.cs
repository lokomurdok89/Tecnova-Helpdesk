using Helpdesk.Domain.Tickets;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Helpdesk.Infrastructure.Tests.Persistence;

public sealed class SqliteFileTests
{
    private const string UserId = "test-user";
    private const string MissingUserId = "missing-user";
    private const int ConstraintViolation = 19;
    private const int ForeignKeyViolation = 787;
    private const int PrimaryKeyViolation = 1555;
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 10, 11, 0, 0, TimeSpan.FromHours(-5));

    [Fact]
    public async Task MigrationCreatesEmptySchemaAndReapplyingItPreservesDataAfterReopen()
    {
        using var file = new SqliteFile();
        Assert.False(File.Exists(file.Path));

        int ticketId;
        int commentId;
        string[] appliedMigrations;
        var changedAt = CreatedAt.AddMinutes(5);
        await using (var db = file.Open())
        {
            await db.Database.MigrateAsync();
            Assert.True(File.Exists(file.Path));
            appliedMigrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
            Assert.Contains(appliedMigrations, name => name.EndsWith("_InitialSchema", StringComparison.Ordinal));
            Assert.Empty(await db.Users.ToListAsync());
            Assert.Empty(await db.Tickets.ToListAsync());
            Assert.Empty(await db.Comments.ToListAsync());
            Assert.Empty(await db.StatusTransitions.ToListAsync());

            var ticket = await InsertTicketAsync(db, addUser: true);
            var comment = NewComment(ticket.Id, UserId);
            db.Comments.Add(comment);
            db.StatusTransitions.AddRange(ticket.ChangeStatus(TicketStatus.Resolved, UserId, changedAt));
            await db.SaveChangesAsync();

            ticketId = ticket.Id;
            commentId = comment.Id;
            Assert.True(ticketId > 0);
            Assert.True(commentId > 0);
        }

        file.ClearPool();
        await using (var db = file.Open())
        {
            await db.Database.MigrateAsync();
            Assert.Equal(appliedMigrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());

            var user = Assert.Single(await db.Users.AsNoTracking().ToListAsync());
            var ticket = Assert.Single(await db.Tickets.AsNoTracking().ToListAsync());
            var comment = Assert.Single(await db.Comments.AsNoTracking().ToListAsync());
            var history = await db.StatusTransitions.AsNoTracking().OrderBy(step => step.Sequence).ToListAsync();

            Assert.Equal(UserId, user.Id);
            Assert.Equal(ticketId, ticket.Id);
            Assert.Equal(user.Id, ticket.CreatedBy);
            Assert.Equal(TicketStatus.Resolved, ticket.Status);
            Assert.Equal(2, ticket.LastStatusSequence);
            Assert.Equal(CreatedAt.ToUniversalTime(), ticket.CreatedAt);
            Assert.Equal(changedAt.ToUniversalTime(), ticket.UpdatedAt);
            Assert.Equal(TimeSpan.Zero, ticket.CreatedAt.Offset);
            Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);

            Assert.Equal(commentId, comment.Id);
            Assert.Equal(ticket.Id, comment.TicketId);
            Assert.Equal(user.Id, comment.CreatedBy);
            Assert.Equal(CreatedAt.AddMinutes(1).ToUniversalTime(), comment.CreatedAt);
            Assert.Equal(TimeSpan.Zero, comment.CreatedAt.Offset);
            Assert.Equal(new[]
            {
                new TicketStatusTransition(ticket.Id, 1, TicketStatus.Open, TicketStatus.InProgress,
                    changedAt.ToUniversalTime(), user.Id),
                new TicketStatusTransition(ticket.Id, 2, TicketStatus.InProgress, TicketStatus.Resolved,
                    changedAt.ToUniversalTime(), user.Id)
            }, history);
            Assert.All(history, step => Assert.Equal(TimeSpan.Zero, step.ChangedAt.Offset));
        }
    }

    [Fact]
    public async Task ForeignKeysRejectOrphanedTicketsCommentsAndTransitions()
    {
        using var file = new SqliteFile();
        int ticketId;
        await using (var db = file.Open())
        {
            await db.Database.MigrateAsync();
            ticketId = (await InsertTicketAsync(db, addUser: true)).Id;
        }

        await AssertConstraintAsync(file, db => db.Tickets.Add(NewTicket(MissingUserId)), ForeignKeyViolation);
        await AssertConstraintAsync(file, db => db.Comments.Add(NewComment(ticketId + 1, UserId)), ForeignKeyViolation);
        await AssertConstraintAsync(file, db => db.Comments.Add(NewComment(ticketId, MissingUserId)), ForeignKeyViolation);
        await AssertConstraintAsync(file,
            db => db.StatusTransitions.Add(NewStep(ticketId + 1, UserId)), ForeignKeyViolation);
        await AssertConstraintAsync(file,
            db => db.StatusTransitions.Add(NewStep(ticketId, MissingUserId)), ForeignKeyViolation);
    }

    [Fact]
    public async Task SequenceIsUniqueForTheSameTicketButCanRepeatAcrossTickets()
    {
        using var file = new SqliteFile();
        int firstId;
        await using (var db = file.Open())
        {
            await db.Database.MigrateAsync();
            var first = await InsertTicketAsync(db, addUser: true);
            var second = await InsertTicketAsync(db);
            firstId = first.Id;
            db.StatusTransitions.AddRange(first.ChangeStatus(TicketStatus.InProgress, UserId, CreatedAt));
            db.StatusTransitions.AddRange(second.ChangeStatus(TicketStatus.InProgress, UserId, CreatedAt));
            await db.SaveChangesAsync();
        }

        await AssertConstraintAsync(file, db => db.StatusTransitions.Add(NewStep(firstId, UserId)), PrimaryKeyViolation);

        await using var reopened = file.Open();
        Assert.Equal(2, await reopened.StatusTransitions.CountAsync(step => step.Sequence == 1));
    }

    [Fact]
    public async Task AFailedLaterWriteRollsBackTicketAndEarlierNewHistoryStep()
    {
        using var file = new SqliteFile();
        int ticketId;
        var previouslyUpdatedAt = CreatedAt.AddMinutes(5);
        await using (var db = file.Open())
        {
            await db.Database.MigrateAsync();
            var ticket = await InsertTicketAsync(db, addUser: true);
            ticketId = ticket.Id;
            db.StatusTransitions.AddRange(ticket.ChangeStatus(TicketStatus.InProgress, UserId, previouslyUpdatedAt));
            await db.SaveChangesAsync();
        }

        await using (var db = file.Open())
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var ticket = await db.Tickets.SingleAsync(t => t.Id == ticketId);
            var steps = ticket.ChangeStatus(TicketStatus.Closed, UserId, CreatedAt.AddMinutes(10));

            db.StatusTransitions.Add(steps[0]);
            await db.SaveChangesAsync();
            Assert.Equal(TicketStatus.Closed, (await db.Tickets.AsNoTracking().SingleAsync()).Status);
            Assert.True(await db.StatusTransitions.AnyAsync(step => step.Sequence == 2));

            db.StatusTransitions.Add(steps[1] with { ChangedBy = MissingUserId });
            await AssertConstraintFailureAsync(db, ForeignKeyViolation);
            await transaction.RollbackAsync();
        }

        file.ClearPool();
        await using var reopened = file.Open();
        var persisted = await reopened.Tickets.AsNoTracking().SingleAsync(t => t.Id == ticketId);
        Assert.Equal(TicketStatus.InProgress, persisted.Status);
        Assert.Equal(previouslyUpdatedAt.ToUniversalTime(), persisted.UpdatedAt);
        Assert.Equal(1, persisted.LastStatusSequence);
        var step = await reopened.StatusTransitions.AsNoTracking().SingleAsync();
        Assert.Equal(new TicketStatusTransition(ticketId, 1, TicketStatus.Open, TicketStatus.InProgress,
            previouslyUpdatedAt.ToUniversalTime(), UserId), step);
    }

    [Fact]
    public async Task TicketOrderingUsesUtcChronologyAndIdTieBreakInSqlite()
    {
        using var file = new SqliteFile();
        await using var db = file.Open();
        await db.Database.MigrateAsync();
        AddUser(db);
        var older = NewTicket(UserId, CreatedAt.AddMinutes(-1).ToOffset(TimeSpan.FromHours(9)));
        var newer = NewTicket(UserId);
        var sameInstant = NewTicket(UserId, CreatedAt.ToOffset(TimeSpan.FromHours(3)));
        db.Tickets.AddRange(older, newer, sameInstant);
        await db.SaveChangesAsync();

        var orderedIds = await db.Tickets.Where(ticket => ticket.CreatedBy == UserId)
            .OrderByDescending(ticket => ticket.CreatedAt).ThenByDescending(ticket => ticket.Id)
            .Select(ticket => ticket.Id).ToListAsync();

        Assert.Equal(new[] { sameInstant.Id, newer.Id, older.Id }, orderedIds);
    }

    private static async Task<Ticket> InsertTicketAsync(HelpdeskDbContext db, bool addUser = false)
    {
        if (addUser)
        {
            AddUser(db);
        }

        var ticket = NewTicket(UserId);
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        return ticket;
    }

    private static void AddUser(HelpdeskDbContext db) => db.Users.Add(new UserAccount
    {
        Id = UserId,
        Email = "sqlite-fixture@example.test",
        DisplayName = "SQLite fixture",
        PasswordHash = "test-fixture-not-a-real-password-hash"
    });

    private static Ticket NewTicket(string userId, DateTimeOffset? timestamp = null) =>
        Ticket.Create("Printer offline", "The printer is not responding.", TicketPriority.High, userId,
            timestamp ?? CreatedAt);

    private static TicketComment NewComment(int ticketId, string userId) => new()
    {
        TicketId = ticketId,
        Text = "Restart attempted.",
        CreatedAt = CreatedAt.AddMinutes(1),
        CreatedBy = userId
    };

    private static TicketStatusTransition NewStep(int ticketId, string userId) =>
        new(ticketId, 1, TicketStatus.Open, TicketStatus.InProgress, CreatedAt, userId);

    private static async Task AssertConstraintAsync(SqliteFile file, Action<HelpdeskDbContext> add, int errorCode)
    {
        await using var db = file.Open();
        add(db);
        await AssertConstraintFailureAsync(db, errorCode);
    }

    private static async Task AssertConstraintFailureAsync(HelpdeskDbContext db, int errorCode)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var sqliteError = Assert.IsType<SqliteException>(error.InnerException);
        Assert.Equal(ConstraintViolation, sqliteError.SqliteErrorCode);
        Assert.Equal(errorCode, sqliteError.SqliteExtendedErrorCode);
    }
}
