using Helpdesk.Application.Models.Authentication;

namespace Helpdesk.Application.Abstractions.Authentication;

public interface IAccountDirectory
{
    Task<CurrentAccount?> FindEnabledAsync(string id, CancellationToken cancellationToken);
    // Only the distinction between zero, one and multiple candidates matters.
    Task<IReadOnlyList<string>> FindEnabledSupportCandidatesAsync(CancellationToken cancellationToken);
}
