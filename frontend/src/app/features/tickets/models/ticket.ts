import { TicketSummary } from './ticket-summary';

export interface Ticket extends TicketSummary {
  readonly description: string;
  readonly updatedAt: string;
  readonly createdBy: string;
}
