using Helpdesk.Domain.Identity;

namespace Helpdesk.Infrastructure.Persistence.Models;

public sealed class TicketComment
{
    public int Id { get; private set; }
    public required int TicketId { get; init; }
    public required string Text { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required string CreatedBy { get; init; }
    public UserRole AuthorKind { get; init; } = UserRole.Requester;
}
