import { TicketPriority } from '../../tickets/models/ticket-priority';
import { TicketStatus } from '../../tickets/models/ticket-status';
import { TicketSummary } from '../../tickets/models/ticket-summary';

export interface DashboardSummary {
  readonly total: number;
  readonly activeCritical: number;
  readonly byStatus: Readonly<Record<TicketStatus, number>>;
  readonly byPriority: Readonly<Record<TicketPriority, number>>;
  readonly recentTickets: readonly TicketSummary[];
}
