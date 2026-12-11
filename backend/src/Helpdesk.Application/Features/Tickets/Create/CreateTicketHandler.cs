using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.Create;

internal sealed class CreateTicketHandler(ITicketRepository tickets, TicketAccess access, TimeProvider clock)
    : IRequestHandler<CreateTicketCommand, Ticket>
{
    public async Task<Ticket> Handle(CreateTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = Ticket.Create(request.Title!, request.Description!, Enum.Parse<TicketPriority>(request.Priority!),
            access.WriteActor.Id, clock.GetUtcNow());
        await tickets.AddAsync(ticket, cancellationToken);
        return ticket;
    }
}
