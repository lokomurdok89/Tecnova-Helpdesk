namespace Helpdesk.Application.Models.Tickets;

public sealed record TicketDashboard(int Total, int ActiveCritical, IReadOnlyDictionary<string, int> ByStatus,
    IReadOnlyDictionary<string, int> ByPriority, IReadOnlyList<TicketListItem> RecentTickets);
