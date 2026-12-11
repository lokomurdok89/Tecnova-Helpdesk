using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Models.Tickets;

public sealed record TicketListItem(int Id, string Title, TicketPriority Priority, TicketStatus Status, DateTimeOffset CreatedAt);
