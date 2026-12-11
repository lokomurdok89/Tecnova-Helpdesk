using Helpdesk.Domain.Identity;

namespace Helpdesk.Application.Models.Authentication;

public sealed record CurrentAccount(string Id, string DisplayName, UserRole Role);
