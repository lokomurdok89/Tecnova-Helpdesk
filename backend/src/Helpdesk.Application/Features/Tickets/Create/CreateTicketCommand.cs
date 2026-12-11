using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.Create;

public sealed record CreateTicketCommand(string? Title, string? Description, string? Priority) : IRequest<Ticket>, ITicketWriteRequest
{
    int? ITicketWriteRequest.AuthorizationTicketId => null;
    bool ITicketWriteRequest.RequiresRequester => true;
}
