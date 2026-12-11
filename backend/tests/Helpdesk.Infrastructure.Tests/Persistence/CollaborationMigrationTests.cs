using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Helpdesk.Infrastructure.Tests.Persistence;

public sealed class CollaborationMigrationTests
{
    [Fact]
    public async Task UpgradeFromInitialSchemaPreservesExistingRowsAndAddsSafeDefaults()
    {
        using var file = new SqliteFile();
        const string owner = "legacy-requester";
        const string hash = "legacy-opaque-test-value";
        const int ticketId = 42;
        const int commentId = 91;
        var created = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        await using (var db = file.Open())
        {
            var initial = db.Database.GetMigrations().Single(name => name.EndsWith("_InitialSchema", StringComparison.Ordinal));
            await db.GetService<IMigrator>().MigrateAsync(initial);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Users (Id, Email, DisplayName, PasswordHash) VALUES ({owner}, 'old@example.test', 'Prior user', {hash});
                INSERT INTO Tickets (Id, Title, Description, Priority, Status, CreatedAt, UpdatedAt, CreatedBy, LastStatusSequence)
                  VALUES ({ticketId}, 'Prior ticket', 'Description before upgrade.', 'High', 'InProgress',
                    {created.UtcTicks}, {created.AddMinutes(1).UtcTicks}, {owner}, 1);
                INSERT INTO Comments (Id, TicketId, Text, CreatedAt, CreatedBy)
                  VALUES ({commentId}, {ticketId}, 'Prior comment', {created.UtcTicks}, {owner});
                INSERT INTO TicketStatusTransitions (TicketId, Sequence, FromStatus, ToStatus, ChangedAt, ChangedBy)
                  VALUES ({ticketId}, 1, 'Open', 'InProgress', {created.AddMinutes(1).UtcTicks}, {owner});
                """);
            await db.Database.MigrateAsync();
        }

        file.ClearPool();
        await using var reopened = file.Open();
        var user = await reopened.Users.AsNoTracking().SingleAsync();
        Assert.Equal((owner, hash, UserRole.Requester, true), (user.Id, user.PasswordHash, user.Role, user.IsEnabled));
        var ticket = await reopened.Tickets.AsNoTracking().SingleAsync();
        Assert.Equal((ticketId, owner, TicketStatus.InProgress, created, created.AddMinutes(1)),
            (ticket.Id, ticket.CreatedBy, ticket.Status, ticket.CreatedAt, ticket.UpdatedAt));
        Assert.Null(ticket.SupportUserId);
        var comment = await reopened.Comments.AsNoTracking().SingleAsync();
        Assert.Equal((commentId, ticketId, owner, "Prior comment", UserRole.Requester),
            (comment.Id, comment.TicketId, comment.CreatedBy, comment.Text, comment.AuthorKind));
        var transition = await reopened.StatusTransitions.AsNoTracking().SingleAsync();
        Assert.Equal(new TicketStatusTransition(ticketId, 1, TicketStatus.Open, TicketStatus.InProgress,
            created.AddMinutes(1), owner), transition);

        var brokenLink = await Assert.ThrowsAsync<SqliteException>(() =>
            reopened.Database.ExecuteSqlInterpolatedAsync($"UPDATE Tickets SET SupportUserId = 'missing' WHERE Id = {ticketId}"));
        Assert.Equal(787, brokenLink.SqliteExtendedErrorCode);
    }
}
