using Helpdesk.Application.Abstractions.Authentication;

namespace Helpdesk.Api.Tests.Identity;

internal sealed class FailingCredentialsVerifier : IUserCredentialsVerifier
{
    public Task<string?> VerifyAsync(string email, string password, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Synthetic adapter failure.", new Exception($"{email}: {password}"));
}
