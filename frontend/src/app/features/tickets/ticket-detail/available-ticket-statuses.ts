import { TicketStatus, ticketStatuses } from '../models/ticket-status';

export function availableTicketStatuses(current: TicketStatus): readonly TicketStatus[] {
  if (current === 'Closed') {
    return [];
  }

  // This list guides the form; the server still owns transition validation.
  return ticketStatuses.filter(status => status !== 'Open' && status !== current);
}
