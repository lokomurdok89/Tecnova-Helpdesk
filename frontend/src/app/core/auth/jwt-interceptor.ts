import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { takeUntil } from 'rxjs';
import { ApiEndpoints } from '../http/api-endpoints';
import { AuthSession } from './auth-session';

export const jwtInterceptor: HttpInterceptorFn = (request, next) => {
  const api = inject(ApiEndpoints);
  if (!api.contains(request.url)) {
    return next(request);
  }

  // Never follow an API redirect with credentials, including login credentials.
  const directRequest = request.clone({
    redirect: 'error',
    ...(request.method === 'GET' ? { cache: 'no-store' as const } : {}),
  });
  if (api.isLogin(request.url) || (request.url === api.session && request.headers.has('Authorization'))) {
    return next(directRequest);
  }

  const session = inject(AuthSession);
  const token = session.getAccessToken();
  return token
    ? next(directRequest.clone({ setHeaders: { Authorization: `Bearer ${token}` } })).pipe(takeUntil(session.changed))
    : next(directRequest);
};
