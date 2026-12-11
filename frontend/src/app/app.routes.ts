import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth-guard';
import { guestGuard } from './core/auth/guest-guard';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Iniciar sesión | Tecnova Helpdesk',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login/login').then(module => module.Login),
  },
  {
    path: 'dashboard',
    title: 'Resumen | Tecnova Helpdesk',
    canActivate: [authGuard],
    loadComponent: () => import('./features/dashboard/dashboard-page/dashboard-page').then(module => module.DashboardPage),
  },
  {
    path: 'tickets',
    canActivateChild: [authGuard],
    loadChildren: () => import('./features/tickets/ticket-routes').then(module => module.ticketRoutes),
  },
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: '**', redirectTo: 'dashboard' },
];
