import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthSession } from './auth-session';

export const guestGuard: CanActivateFn = () =>
  !inject(AuthSession).hasValidSession() || inject(Router).parseUrl('/dashboard');
