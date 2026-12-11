using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.Edit;

internal sealed class EditTicketHandler(ITicketRepository tickets, TicketAccess access, TimeProvider clock)
    : IRequestHandler<EditTicketCommand, Ticket>
{
    public async Task<Ticket> Handle(EditTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = access.WriteTicket;
        if (ticket.UpdateDetails(request.Title!, request.Description!, Enum.Parse<TicketPriority>(request.Priority!),
                clock.GetUtcNow()))
        {
            await tickets.SaveChangesAsync(cancellationToken);
        }

        return ticket;
    }
}
