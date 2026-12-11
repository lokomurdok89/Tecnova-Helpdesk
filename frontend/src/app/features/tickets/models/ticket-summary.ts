import { TicketPriority } from './ticket-priority';
import { TicketStatus } from './ticket-status';

export interface TicketSummary {
  readonly id: number;
  readonly title: string;
  readonly priority: TicketPriority;
  readonly status: TicketStatus;
  readonly createdAt: string;
}
