import { TicketPriority } from './ticket-priority';

export interface TicketWriteRequest {
  readonly title: string;
  readonly description: string;
  readonly priority: TicketPriority;
}
