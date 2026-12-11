using Helpdesk.Domain.Identity;
using Helpdesk.Infrastructure.Persistence.Models;
using Helpdesk.Infrastructure.Persistence.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Helpdesk.Infrastructure.Persistence.Seeders;

public sealed class DataSeeder(
    HelpdeskDbContext db,
    IPasswordHasher<UserAccount> passwords,
    IConfiguration configuration,
    ILogger<DataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var first = ReadEmail("First");
        var second = ReadEmail("Second");
        if (first == second || first == DemoSupportAccount.Alias || second == DemoSupportAccount.Alias)
        {
            throw new InvalidOperationException("Configure two distinct requester emails outside the reserved support alias.");
        }

        var accounts = new[]
        {
            (Email: first, Section: "First", DisplayName: "Demo 1", Role: UserRole.Requester),
            (Email: second, Section: "Second", DisplayName: "Demo 2", Role: UserRole.Requester),
            (Email: DemoSupportAccount.Alias, Section: "Support", DisplayName: "Soporte", Role: UserRole.Support)
        };
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var emails = accounts.Select(account => account.Email).ToArray();
        var existing = await db.Users.Where(user => emails.Contains(user.Email.Trim().ToLower()))
            .Select(user => user.Email.Trim().ToLower()).ToListAsync(cancellationToken);

        foreach (var account in accounts.Where(account => !existing.Contains(account.Email)))
        {
            var password = Required(account.Section, "Password");
            var user = new UserAccount
            {
                Id = Guid.NewGuid().ToString("N"),
                Email = account.Email,
                DisplayName = account.DisplayName,
                Role = account.Role,
                PasswordHash = ""
            };
            user.PasswordHash = passwords.HashPassword(user, password);
            db.Users.Add(user);
        }

        var inserted = await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Demo account initialization inserted {AccountCount} accounts", inserted);
    }

    private string ReadEmail(string account) => SqliteUserCredentialsVerifier.NormalizeEmail(Required(account, "Email"));

    private string Required(string account, string field)
    {
        var key = $"DemoUsers:{account}:{field}";
        var value = configuration[key];
        return !string.IsNullOrWhiteSpace(value) ? value : throw new InvalidOperationException($"Configure {key}.");
    }
}
