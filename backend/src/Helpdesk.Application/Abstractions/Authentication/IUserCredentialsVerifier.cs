namespace Helpdesk.Application.Abstractions.Authentication;

public interface IUserCredentialsVerifier
{
    Task<string?> VerifyAsync(string email, string password, CancellationToken cancellationToken);
}
