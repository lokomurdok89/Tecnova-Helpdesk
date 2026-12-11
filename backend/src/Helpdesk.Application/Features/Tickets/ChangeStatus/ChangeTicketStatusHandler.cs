using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.ChangeStatus;

internal sealed class ChangeTicketStatusHandler(ITicketRepository tickets, TicketAccess access, TimeProvider clock)
    : IRequestHandler<ChangeTicketStatusCommand, Ticket>
{
    public async Task<Ticket> Handle(ChangeTicketStatusCommand request, CancellationToken cancellationToken)
    {
        var ticket = access.WriteTicket;
        var transitions = ticket.ChangeStatus(Enum.Parse<TicketStatus>(request.Status!), access.WriteActor.Id, clock.GetUtcNow());
        if (transitions.Count > 0)
        {
            await tickets.SaveStatusChangeAsync(transitions, cancellationToken);
        }

        return ticket;
    }
}
