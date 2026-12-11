using Helpdesk.Application.Models.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.GetSupport;

internal sealed class GetTicketSupportHandler(TicketAccess access) : IRequestHandler<GetTicketSupportQuery, TicketSupport>
{
    public async Task<TicketSupport> Handle(GetTicketSupportQuery request, CancellationToken cancellationToken)
    {
        var actor = await access.ActorAsync(cancellationToken);
        return TicketSupport.For(await access.VisibleAsync(request.Id, actor, cancellationToken), actor.Role);
    }
}
