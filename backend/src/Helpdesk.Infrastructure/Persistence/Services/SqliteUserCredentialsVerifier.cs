using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Domain.Identity;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using System.Security.Cryptography;

namespace Helpdesk.Infrastructure.Persistence.Services;

public sealed class SqliteUserCredentialsVerifier(HelpdeskDbContext db, IPasswordHasher<UserAccount> passwords)
    : IUserCredentialsVerifier
{
    private static readonly UserAccount MissingAccount = CreateMissingAccount();

    public async Task<string?> VerifyAsync(string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(email);
        var isDemoAlias = string.Equals(email, DemoSupportAccount.Alias, StringComparison.Ordinal);
        var isEmail = MailAddress.TryCreate(normalizedEmail, out var address) && address.Address == normalizedEmail;
        // The literal is only a compatibility credential for an existing, enabled demo support account.
        var account = isDemoAlias || isEmail
            ? await SqliteAccountDirectory.EnabledAccounts(db)
                .SingleOrDefaultAsync(user => user.Email == normalizedEmail && (!isDemoAlias || user.Role == UserRole.Support),
                    cancellationToken)
            : null;

        // Run the platform verifier even when the email does not resolve to an account.
        var candidate = account ?? MissingAccount;
        var result = passwords.VerifyHashedPassword(candidate, candidate.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : account?.Id;
    }

    internal static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static UserAccount CreateMissingAccount()
    {
        var account = new UserAccount { Id = "", Email = "", DisplayName = "", PasswordHash = "" };
        account.PasswordHash = new PasswordHasher<UserAccount>()
            .HashPassword(account, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        return account;
    }
}
