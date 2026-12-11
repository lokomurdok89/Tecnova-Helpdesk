namespace Helpdesk.Application.Models.Authentication;

public sealed class AccessToken(string value, DateTime expiresAt)
{
    public string Value { get; } = value;
    public DateTime ExpiresAt { get; } = expiresAt;
}
