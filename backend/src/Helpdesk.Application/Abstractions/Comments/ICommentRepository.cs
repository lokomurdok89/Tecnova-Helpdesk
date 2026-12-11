using Helpdesk.Application.Models.Authentication;
using Helpdesk.Application.Models.Comments;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Abstractions.Comments;

public interface ICommentRepository
{
    Task<CommentItem> AddAsync(int ticketId, CommentText text, DateTimeOffset createdAt, CurrentAccount actor,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CommentItem>> ListAsync(int ticketId, CancellationToken cancellationToken);
}
