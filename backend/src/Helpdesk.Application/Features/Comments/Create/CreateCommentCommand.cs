using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Models.Comments;
using MediatR;

namespace Helpdesk.Application.Features.Comments.Create;

public sealed record CreateCommentCommand(int TicketId, string? Comment) : IRequest<CommentItem>, ITicketWriteRequest
{
    int? ITicketWriteRequest.AuthorizationTicketId => TicketId;
    bool ITicketWriteRequest.RequiresRequester => false;
}
