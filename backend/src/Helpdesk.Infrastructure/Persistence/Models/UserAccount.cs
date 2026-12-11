using Helpdesk.Domain.Identity;

namespace Helpdesk.Infrastructure.Persistence.Models;

public sealed class UserAccount
{
    public required string Id { get; init; }
    public required string Email { get; set; }
    public required string DisplayName { get; set; }
    public required string PasswordHash { get; set; }
    public UserRole Role { get; init; } = UserRole.Requester;
    public bool IsEnabled { get; set; } = true;
}
