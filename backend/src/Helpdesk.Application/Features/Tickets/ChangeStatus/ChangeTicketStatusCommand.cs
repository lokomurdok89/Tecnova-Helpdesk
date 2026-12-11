using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.ChangeStatus;

public sealed record ChangeTicketStatusCommand(int Id, string? Status) : IRequest<Ticket>, ITicketWriteRequest
{
    int? ITicketWriteRequest.AuthorizationTicketId => Id;
    bool ITicketWriteRequest.RequiresRequester => true;
}
