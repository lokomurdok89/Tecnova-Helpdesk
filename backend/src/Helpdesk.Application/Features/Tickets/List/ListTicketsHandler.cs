using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Models.Tickets;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.List;

internal sealed class ListTicketsHandler(ITicketRepository tickets, TicketAccess access)
    : IRequestHandler<ListTicketsQuery, TicketPage>
{
    public async Task<TicketPage> Handle(ListTicketsQuery request, CancellationToken cancellationToken) =>
        await tickets.ListVisibleAsync(await access.ActorAsync(cancellationToken),
            request.Status is null ? null : Enum.Parse<TicketStatus>(request.Status),
            request.Priority is null ? null : Enum.Parse<TicketPriority>(request.Priority),
            request.Q, request.Page, request.PageSize, cancellationToken);
}
