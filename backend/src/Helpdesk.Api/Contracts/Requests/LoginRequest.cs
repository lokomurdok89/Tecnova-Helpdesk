namespace Helpdesk.Api.Contracts.Requests;

public sealed class LoginRequest
{
    public string? Email { get; init; }
    public string? Password { get; init; }
}
