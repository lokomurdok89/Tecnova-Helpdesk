using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Models.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.GetDashboard;

internal sealed class GetDashboardHandler(TicketAccess access, ITicketRepository tickets)
    : IRequestHandler<GetDashboardQuery, TicketDashboard>
{
    public async Task<TicketDashboard> Handle(GetDashboardQuery request, CancellationToken cancellationToken) =>
        await tickets.DashboardAsync(await access.ActorAsync(cancellationToken), cancellationToken);
}
