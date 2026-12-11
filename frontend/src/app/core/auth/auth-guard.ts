import { inject } from '@angular/core';
import { CanActivateChildFn, Router } from '@angular/router';
import { AuthSession } from './auth-session';

export const authGuard: CanActivateChildFn = () =>
  inject(AuthSession).hasValidSession() || inject(Router).parseUrl('/login');
