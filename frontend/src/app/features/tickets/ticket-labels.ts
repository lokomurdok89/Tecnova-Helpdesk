import { TicketPriority } from './models/ticket-priority';
import { TicketStatus } from './models/ticket-status';

export const priorityLabels: Readonly<Record<TicketPriority, string>> = {
  Low: 'Baja',
  Medium: 'Media',
  High: 'Alta',
  Critical: 'Crítica',
};

export const statusLabels: Readonly<Record<TicketStatus, string>> = {
  Open: 'Abierto',
  InProgress: 'En progreso',
  Resolved: 'Resuelto',
  Closed: 'Cerrado',
};
