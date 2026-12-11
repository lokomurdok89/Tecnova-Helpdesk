import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, finalize, throwError } from 'rxjs';
import { AuthSession } from '../auth/auth-session';
import { ApiEndpoints } from './api-endpoints';
import { normalizeApiError } from './normalize-api-error';

export const apiErrorInterceptor: HttpInterceptorFn = (request, next) => {
  const api = inject(ApiEndpoints);
  if (!api.contains(request.url)) {
    return next(request);
  }

  const session = inject(AuthSession);
  const isLogin = api.isLogin(request.url);
  return next(request).pipe(catchError((cause: unknown) => {
    const failure = normalizeApiError(cause, isLogin);
    const failed = throwError(() => failure);
    if (failure.status === 401 && !isLogin) {
      // Deliver this failure before the resulting logout cancels other protected requests.
      return failed.pipe(finalize(() => session.rejectAuthorization(request.headers.get('Authorization'))));
    }

    return failed;
  }));
};
