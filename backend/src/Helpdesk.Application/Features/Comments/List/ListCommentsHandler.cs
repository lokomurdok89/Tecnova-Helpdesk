using Helpdesk.Application.Abstractions.Comments;
using Helpdesk.Application.Features.Tickets;
using Helpdesk.Application.Models.Comments;
using MediatR;

namespace Helpdesk.Application.Features.Comments.List;

internal sealed class ListCommentsHandler(TicketAccess access, ICommentRepository comments)
    : IRequestHandler<ListCommentsQuery, IReadOnlyList<CommentItem>>
{
    public async Task<IReadOnlyList<CommentItem>> Handle(ListCommentsQuery request, CancellationToken cancellationToken)
    {
        var ticket = await access.VisibleAsync(request.TicketId, await access.ActorAsync(cancellationToken), cancellationToken);
        return await comments.ListAsync(ticket.Id, cancellationToken);
    }
}
