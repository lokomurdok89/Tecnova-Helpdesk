using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Persistence.Configuration;
using Helpdesk.Infrastructure.Persistence.Models;
using Helpdesk.Infrastructure.Persistence.Seeders;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tecnova.DemoData;

internal static class DemoSample
{
    private const int TicketCount = 300;
    private const int CommentsPerTicket = 3;
    private const string SupportAlias = "demo.support";

    public static async Task CreateAsync(string root)
    {
        if (!File.Exists(Path.Combine(root, "backend", "Helpdesk.sln")))
        {
            throw new IOException("Run from the root of the Tecnova checkout.");
        }

        var profile = new ConfigurationBuilder().SetBasePath(root)
            .AddJsonFile("backend/src/Helpdesk.Api/appsettings.Demo.json", optional: false).Build();
        var directory = CreateSampleDirectory(root);
        var database = Path.Combine(directory, "helpdesk.sqlite");
        var marker = Path.Combine(directory, "managed-v1");
        if (new[] { database, database + "-wal", database + "-shm", database + "-journal", marker,
            Path.Combine(directory, "runtime.json") }.Any(path => File.Exists(path) || Directory.Exists(path)))
        {
            throw new IOException("An existing sample or database file cannot be seeded again.");
        }

        // Claim the file before using EF; an interrupted setup remains unmarked and cannot be adopted.
        using (File.Open(database, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>();
        HelpdeskSqlite.Configure(options, database);
        await using (var db = new HelpdeskDbContext(options.Options))
        {
            await db.Database.MigrateAsync();
            var seeder = new DataSeeder(db, new PasswordHasher<UserAccount>(), profile, NullLogger<DataSeeder>.Instance);
            await seeder.SeedAsync(CancellationToken.None);
            var first = await FindAccountAsync(db, profile["DemoUsers:First:Email"], UserRole.Requester);
            var second = await FindAccountAsync(db, profile["DemoUsers:Second:Email"], UserRole.Requester);
            var support = await FindAccountAsync(db, SupportAlias, UserRole.Support);
            await InsertFixturesAsync(db, first, second, support);
            if (await db.Users.CountAsync() != 3 || await db.Tickets.CountAsync() != TicketCount ||
                await db.Comments.CountAsync() != TicketCount * CommentsPerTicket)
            {
                throw new InvalidOperationException("Unexpected sample totals.");
            }
        }

        using var output = new StreamWriter(File.Open(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None));
        await output.WriteAsync("Tecnova Helpdesk sample v1");
    }

    private static string CreateSampleDirectory(string root)
    {
        var directory = root;
        foreach (var segment in new[] { "artifacts", "helpdesk-sample" })
        {
            directory = Path.Combine(directory, segment);
            Directory.CreateDirectory(directory);
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("The sample directory must not be a reparse point.");
            }
        }
        return directory;
    }

    private static Task<string> FindAccountAsync(HelpdeskDbContext db, string? email, UserRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var normalized = email.Trim().ToLowerInvariant();
        return db.Users.AsNoTracking().Where(user => user.Email == normalized && user.Role == role && user.IsEnabled)
            .Select(user => user.Id).SingleAsync();
    }

    private static async Task InsertFixturesAsync(HelpdeskDbContext db, string first, string second, string support)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        for (var id = 1; id <= TicketCount; id++)
        {
            var owner = id % 2 == 0 ? second : first;
            var instant = DemoTicketContent.Start.AddMinutes(7L * id);
            var (title, description, status, priority, assigned) = DemoTicketContent.For(id);
            var ticket = Ticket.Restore(id, title, description, priority, TicketStatus.Open, instant, instant, owner, 0);
            if (assigned) { ticket.AssignSupport(support); }

            db.Tickets.Add(ticket);
            db.StatusTransitions.AddRange(ticket.ChangeStatus(status, owner, instant.AddMinutes(2)));
            for (var index = 0; index < CommentsPerTicket; index++)
            {
                // Some support comments intentionally predate an assignment that has since been revoked.
                var supportAuthor = index == 1 && (assigned || id % 7 == 0);
                db.Comments.Add(new TicketComment
                {
                    TicketId = id,
                    Text = DemoTicketContent.Comment(id, index, supportAuthor),
                    CreatedAt = instant.AddMinutes(3 + index),
                    CreatedBy = supportAuthor ? support : owner,
                    AuthorKind = supportAuthor ? UserRole.Support : UserRole.Requester
                });
            }
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
