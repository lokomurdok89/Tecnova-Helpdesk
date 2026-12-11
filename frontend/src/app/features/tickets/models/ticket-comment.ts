import { SessionRole } from '../../../core/auth/session-role';

export interface TicketComment {
  readonly id: number;
  readonly ticketId: number;
  readonly comment: string;
  readonly createdAt: string;
  readonly createdBy: string;
  readonly authorKind: SessionRole;
}
