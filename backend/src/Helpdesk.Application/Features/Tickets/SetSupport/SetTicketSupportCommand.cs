using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Models.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.SetSupport;

public sealed record SetTicketSupportCommand(int Id, bool Assign) : IRequest<TicketSupport>, ITicketWriteRequest
{
    int? ITicketWriteRequest.AuthorizationTicketId => Id;
    bool ITicketWriteRequest.RequiresRequester => true;
}
