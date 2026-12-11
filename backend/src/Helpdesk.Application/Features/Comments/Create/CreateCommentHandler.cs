using Helpdesk.Application.Abstractions.Comments;
using Helpdesk.Application.Features.Tickets;
using Helpdesk.Application.Models.Comments;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Comments.Create;

internal sealed class CreateCommentHandler(TicketAccess access, ICommentRepository comments,
    TimeProvider clock) : IRequestHandler<CreateCommentCommand, CommentItem>
{
    public Task<CommentItem> Handle(CreateCommentCommand request, CancellationToken cancellationToken) =>
        comments.AddAsync(access.WriteTicket.Id, new CommentText(request.Comment!), clock.GetUtcNow(), access.WriteActor,
            cancellationToken);
}
