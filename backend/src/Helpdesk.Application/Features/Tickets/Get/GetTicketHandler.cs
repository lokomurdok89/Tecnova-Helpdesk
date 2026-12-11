using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.Get;

internal sealed class GetTicketHandler(TicketAccess access)
    : IRequestHandler<GetTicketQuery, Ticket>
{
    public async Task<Ticket> Handle(GetTicketQuery request, CancellationToken cancellationToken) =>
        await access.VisibleAsync(request.Id, await access.ActorAsync(cancellationToken), cancellationToken);
}
