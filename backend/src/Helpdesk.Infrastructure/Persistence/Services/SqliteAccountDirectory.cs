using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Models.Authentication;
using Helpdesk.Domain.Identity;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Infrastructure.Persistence.Services;

internal sealed class SqliteAccountDirectory(HelpdeskDbContext db) : IAccountDirectory
{
    public Task<CurrentAccount?> FindEnabledAsync(string id, CancellationToken cancellationToken) =>
        EnabledAccounts(db).Where(user => user.Id == id)
            .Select(user => new CurrentAccount(user.Id, user.DisplayName, user.Role))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> FindEnabledSupportCandidatesAsync(CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(user => user.IsEnabled && user.Role == UserRole.Support)
            .Select(user => user.Id).Take(2).ToListAsync(cancellationToken);

    internal static IQueryable<UserAccount> EnabledAccounts(HelpdeskDbContext context) =>
        context.Users.AsNoTracking().Where(user => user.IsEnabled &&
            (user.Role == UserRole.Support || (user.Role == UserRole.Requester && user.Email.Contains("@"))));
}
