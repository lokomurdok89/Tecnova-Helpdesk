namespace Helpdesk.Application.Models.Tickets;

public sealed record TicketPage(IReadOnlyList<TicketListItem> Items, int Page, int PageSize, int Total);
