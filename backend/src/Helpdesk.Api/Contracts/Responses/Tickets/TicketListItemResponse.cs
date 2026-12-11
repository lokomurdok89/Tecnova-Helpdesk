using Helpdesk.Application.Models.Tickets;

namespace Helpdesk.Api.Contracts.Responses.Tickets;

public sealed record TicketListItemResponse(int Id, string Title, string Priority, string Status, DateTime CreatedAt)
{
    internal static TicketListItemResponse From(TicketListItem ticket) =>
        new(ticket.Id, ticket.Title, ticket.Priority.ToString(), ticket.Status.ToString(), ticket.CreatedAt.UtcDateTime);
}
