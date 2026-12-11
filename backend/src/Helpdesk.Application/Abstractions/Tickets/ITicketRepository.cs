using Helpdesk.Application.Models.Authentication;
using Helpdesk.Application.Models.Tickets;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Abstractions.Tickets;

public interface ITicketRepository
{
    Task AddAsync(Ticket ticket, CancellationToken cancellationToken);
    Task<Ticket?> FindVisibleAsync(int id, CurrentAccount actor, CancellationToken cancellationToken);
    Task<TicketPage> ListVisibleAsync(CurrentAccount actor, TicketStatus? status, TicketPriority? priority, string? search,
        int page, int pageSize, CancellationToken cancellationToken);
    Task<TicketDashboard> DashboardAsync(CurrentAccount actor, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task SaveStatusChangeAsync(IReadOnlyList<TicketStatusTransition> transitions, CancellationToken cancellationToken);
}
