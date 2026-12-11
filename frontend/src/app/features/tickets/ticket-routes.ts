import { Routes } from '@angular/router';
import { requesterGuard } from '../../core/auth/requester-guard';

export const ticketRoutes: Routes = [
  {
    path: '',
    title: 'Bandeja | Tecnova Helpdesk',
    loadComponent: () => import('./ticket-list/ticket-list').then(module => module.TicketList),
  },
  {
    path: 'new',
    canActivate: [requesterGuard],
    title: 'Nuevo ticket | Tecnova Helpdesk',
    loadComponent: () => import('./ticket-form/ticket-form').then(module => module.TicketForm),
  },
  {
    path: ':id/edit',
    canActivate: [requesterGuard],
    title: 'Editar ticket | Tecnova Helpdesk',
    data: { editing: true },
    loadComponent: () => import('./ticket-form/ticket-form').then(module => module.TicketForm),
  },
  {
    path: ':id',
    title: 'Detalle del ticket | Tecnova Helpdesk',
    loadComponent: () => import('./ticket-detail/ticket-detail').then(module => module.TicketDetail),
  },
];
