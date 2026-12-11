import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable, map, switchMap } from 'rxjs';
import { ApiEndpoints } from '../http/api-endpoints';
import { ApiFailure } from '../http/api-failure';
import { AuthSession } from './auth-session';
import { LoginRequest } from './login-request';
import { LoginResponse } from './login-response';
import { SessionUser } from './session-user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiEndpoints);
  private readonly session = inject(AuthSession);

  login(request: LoginRequest): Observable<void> {
    return this.http.post<LoginResponse>(this.api.login, request).pipe(
      switchMap(response => {
        if (typeof response?.accessToken !== 'string' || !response.accessToken ||
            typeof response.expiresAt !== 'string' || !(Date.parse(response.expiresAt) > Date.now())) {
          throw new ApiFailure(500);
        }

        return this.http.get<unknown>(this.api.session, {
          headers: { Authorization: `Bearer ${response.accessToken}` },
          cache: 'no-store',
        }).pipe(map(profile => {
          if (!(Date.parse(response.expiresAt) > Date.now())) {
            throw new ApiFailure(401);
          }
          this.session.establish(response, readSessionUser(profile));
        }));
      }),
    );
  }
}

function readSessionUser(value: unknown): SessionUser {
  if (!value || typeof value !== 'object' ||
      !('id' in value) || typeof value.id !== 'string' || !value.id ||
      !('displayName' in value) || typeof value.displayName !== 'string' || !value.displayName ||
      !('role' in value) || (value.role !== 'Requester' && value.role !== 'Support')) {
    throw new ApiFailure(500);
  }

  return { id: value.id, displayName: value.displayName, role: value.role };
}
