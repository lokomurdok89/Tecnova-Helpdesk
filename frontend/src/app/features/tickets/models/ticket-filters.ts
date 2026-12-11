import { TicketPriority } from './ticket-priority';
import { TicketStatus } from './ticket-status';

export interface TicketFilters {
  readonly q: string;
  readonly status: TicketStatus | '';
  readonly priority: TicketPriority | '';
}
