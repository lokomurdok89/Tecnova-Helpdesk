namespace Helpdesk.Domain.Tickets;

public sealed class InvalidTicketStatusTransitionException(TicketStatus fromStatus, TicketStatus toStatus)
    : InvalidOperationException($"Cannot change ticket status from {fromStatus} to {toStatus}.")
{
    public TicketStatus FromStatus { get; } = fromStatus;
    public TicketStatus ToStatus { get; } = toStatus;
}
