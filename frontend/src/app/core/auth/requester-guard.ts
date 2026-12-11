import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthSession } from './auth-session';

export const requesterGuard: CanActivateFn = route => {
  const id = route.paramMap.get('id');
  return inject(AuthSession).user()?.role === 'Requester' ||
    inject(Router).createUrlTree(id === null ? ['/tickets'] : ['/tickets', id]);
};
