namespace Helpdesk.Domain.Tickets;

public sealed record TicketStatusTransition(
    int TicketId,
    int Sequence,
    TicketStatus FromStatus,
    TicketStatus ToStatus,
    DateTimeOffset ChangedAt,
    string ChangedBy);
