import { TicketFilters } from './ticket-filters';

export interface TicketQuery extends TicketFilters {
  readonly page: number;
  readonly pageSize: number;
}
