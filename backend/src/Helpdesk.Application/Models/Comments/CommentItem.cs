using Helpdesk.Domain.Identity;

namespace Helpdesk.Application.Models.Comments;

public sealed record CommentItem(int Id, int TicketId, string Text, DateTimeOffset CreatedAt, string CreatedBy, UserRole AuthorKind);
