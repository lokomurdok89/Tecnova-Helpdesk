namespace Helpdesk.Api.Contracts.Responses;

public sealed class LoginResponse(string accessToken, DateTime expiresAt)
{
    public string AccessToken { get; } = accessToken;
    public DateTime ExpiresAt { get; } = expiresAt;
}
