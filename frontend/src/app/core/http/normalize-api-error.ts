import { HttpErrorResponse } from '@angular/common/http';
import { ApiFailure } from './api-failure';
import { ambiguousSupportTitle, invalidCredentialsMessage } from './api-messages';

export function normalizeApiError(cause: unknown, isLogin: boolean): ApiFailure {
  if (!(cause instanceof HttpErrorResponse)) {
    return ApiFailure.from(cause);
  }

  const { status } = cause;
  const body: unknown = cause.error;
  const traceId = body && typeof body === 'object' && 'traceId' in body &&
    typeof body.traceId === 'string' && body.traceId ? body.traceId : null;

  let fields: Record<string, readonly string[]> = {};
  if (status === 400 && body && typeof body === 'object' && 'errors' in body &&
      body.errors && typeof body.errors === 'object') {
    fields = Object.fromEntries(Object.entries(body.errors).filter(
      (entry): entry is [string, string[]] => Array.isArray(entry[1]) &&
        entry[1].every((message: unknown) => typeof message === 'string'),
    ));
  }

  const ambiguousSupport = status === 409 && body && typeof body === 'object' &&
    'title' in body && body.title === ambiguousSupportTitle;
  const message = ambiguousSupport ? ambiguousSupportTitle : isLogin && status === 401 ? invalidCredentialsMessage : undefined;
  return new ApiFailure(status, message, traceId, fields);
}
