using Helpdesk.Application.Models.Tickets;

namespace Helpdesk.Api.Contracts.Responses.Tickets;

public sealed record DashboardResponse(int Total, int ActiveCritical, IReadOnlyDictionary<string, int> ByStatus,
    IReadOnlyDictionary<string, int> ByPriority, IReadOnlyList<TicketListItemResponse> RecentTickets)
{
    internal static DashboardResponse From(TicketDashboard dashboard) => new(dashboard.Total, dashboard.ActiveCritical,
        dashboard.ByStatus, dashboard.ByPriority, dashboard.RecentTickets.Select(TicketListItemResponse.From).ToArray());
}
