using Helpdesk.Domain.Tickets;

namespace Helpdesk.Api.Contracts.Responses.Tickets;

public sealed record TicketResponse(int Id, string Title, string Description, string Priority, string Status,
    DateTime CreatedAt, DateTime UpdatedAt, string CreatedBy)
{
    internal static TicketResponse From(Ticket ticket) =>
        new(ticket.Id, ticket.Title, ticket.Description, ticket.Priority.ToString(), ticket.Status.ToString(),
            ticket.CreatedAt.UtcDateTime, ticket.UpdatedAt.UtcDateTime, ticket.CreatedBy);
}
