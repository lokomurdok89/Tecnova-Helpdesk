using Helpdesk.Application.Models.Tickets;

namespace Helpdesk.Api.Contracts.Responses.Tickets;

public sealed record TicketPageResponse(IReadOnlyList<TicketListItemResponse> Items, int Page, int PageSize, int Total)
{
    internal static TicketPageResponse From(TicketPage page) =>
        new(page.Items.Select(TicketListItemResponse.From).ToArray(), page.Page, page.PageSize, page.Total);
}
