using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.Edit;

public sealed record EditTicketCommand(int Id, string? Title, string? Description, string? Priority) : IRequest<Ticket>, ITicketWriteRequest
{
    int? ITicketWriteRequest.AuthorizationTicketId => Id;
    bool ITicketWriteRequest.RequiresRequester => true;
}
