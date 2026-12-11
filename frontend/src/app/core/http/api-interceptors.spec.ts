import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from '../auth/auth-service';
import { AuthSession } from '../auth/auth-session';
import { jwtInterceptor } from '../auth/jwt-interceptor';
import { SessionUser } from '../auth/session-user';
import { API_BASE_URL } from './api-base-url';
import { apiErrorInterceptor } from './api-error-interceptor';
import { ApiFailure } from './api-failure';

const requester: SessionUser = { id: 'test-user', displayName: 'Solicitante', role: 'Requester' };

describe('Helpdesk API interceptors', () => {
  const base = 'https://helpdesk.example.test/api';
  let http: HttpClient;
  let backend: HttpTestingController;
  let session: AuthSession;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([jwtInterceptor, apiErrorInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: base },
      ],
    });

    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    session = TestBed.inject(AuthSession);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  afterEach(() => backend.verify());

  it('logs in with only email and password and installs the returned JWT in memory', async () => {
    const input = { email: 'person@example.test', password: 'test-password' };
    const completed = firstValueFrom(TestBed.inject(AuthService).login(input));
    const request = backend.expectOne(`${base}/auth/login`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(input);
    expect(request.request.headers.has('Authorization')).toBe(false);
    expect(request.request.redirect).toBe('error');
    request.flush({ accessToken: 'test-bearer', expiresAt: new Date(Date.now() + 60_000).toISOString() });
    expect(session.getAccessToken()).toBeNull();
    const profile = backend.expectOne({ method: 'GET', url: `${base}/session` });
    expect(profile.request.headers.get('Authorization')).toBe('Bearer test-bearer');
    expect(profile.request.cache).toBe('no-store');
    profile.flush(requester);
    await completed;
    expect(session.getAccessToken()).toBe('test-bearer');
    expect(session.user()).toEqual(requester);
  });

  it('does not attach the JWT outside the configured path and origin, or to login', () => {
    session.establish({ accessToken: 'test-token', expiresAt: new Date(Date.now() + 60_000).toISOString() }, requester);

    for (const url of [
      'https://other.example.test/api/tickets',
      'https://helpdesk.example.test.other.test/api/tickets',
      'https://helpdesk.example.test/api-other/tickets',
      'https://helpdesk.example.test/api/../public',
      `${base}/auth/login?request=login`,
    ]) {
      http.get(url).subscribe();
      const request = backend.expectOne(url);
      expect(request.request.headers.has('Authorization')).toBe(false);
      request.flush({});
    }

    http.get(`${base}/tickets`).subscribe();
    const request = backend.expectOne(`${base}/tickets`);
    expect(request.request.headers.get('Authorization')).toBe('Bearer test-token');
    expect(request.request.redirect).toBe('error');
    request.flush({});
  });

  it('handles credential and protected failures differently', async () => {
    session.establish({ accessToken: 'test-token', expiresAt: new Date(Date.now() + 60_000).toISOString() }, requester);
    const login = firstValueFrom(http.post(`${base}/auth/login`, {}));
    const loginFailure = expect(login).rejects.toMatchObject({ status: 401, message: 'Correo o contraseña incorrectos' });
    backend.expectOne(`${base}/auth/login`).flush({}, { status: 401, statusText: 'Unauthorized' });
    await loginFailure;
    expect(session.isAuthenticated()).toBe(true);

    const api = firstValueFrom(http.get(`${base}/tickets`));
    const apiFailure = expect(api).rejects.toMatchObject({ status: 401, message: 'Autenticación requerida' });
    backend.expectOne(`${base}/tickets`).flush({}, { status: 401, statusText: 'Unauthorized' });
    await apiFailure;
    expect(session.isAuthenticated()).toBe(false);
  });

  it('does not establish credentials for an invalid server role', async () => {
    const completed = firstValueFrom(TestBed.inject(AuthService).login({
      email: 'demo.support', password: 'test-password',
    }));
    const failure = expect(completed).rejects.toMatchObject({ status: 500 });
    backend.expectOne(`${base}/auth/login`).flush({
      accessToken: 'test-bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    backend.expectOne(`${base}/session`).flush({ ...requester, role: 'Admin' });
    await failure;
    expect(session.user()).toBeNull();
    expect(session.getAccessToken()).toBeNull();
  });

  it('cancels protected requests for a replaced session and sends subsequent requests with the new JWT', () => {
    const expiresAt = new Date(Date.now() + 60_000).toISOString();
    session.establish({ accessToken: 'requester-token', expiresAt }, requester);
    const received = vi.fn();
    http.get(`${base}/dashboard`).subscribe(received);
    const stale = backend.expectOne(`${base}/dashboard`);
    expect(stale.request.headers.get('Authorization')).toBe('Bearer requester-token');
    expect(stale.request.cache).toBe('no-store');

    session.establish({ accessToken: 'support-token', expiresAt }, { ...requester, id: 'support', role: 'Support' });
    expect(stale.cancelled).toBe(true);
    expect(received).not.toHaveBeenCalled();
    http.get(`${base}/dashboard`).subscribe(received);
    const fresh = backend.expectOne(`${base}/dashboard`);
    expect(fresh.request.headers.get('Authorization')).toBe('Bearer support-token');
    fresh.flush({ total: 0 });
    expect(received).toHaveBeenCalledWith({ total: 0 });
  });

  it('normalizes validation fields and hides internal server payloads', async () => {
    const bad = firstValueFrom(http.post(`${base}/tickets`, {}));
    const validation = expect(bad).rejects.toMatchObject({
      status: 400,
      fields: { title: ['Title validation'] },
      traceId: 'test-trace',
    });
    backend.expectOne(`${base}/tickets`).flush({
      errors: { title: ['Title validation'], invalidField: [1] },
      traceId: 'test-trace',
    }, { status: 400, statusText: 'Bad Request' });
    await validation;

    const failed = firstValueFrom(http.get(`${base}/tickets`));
    const serverFailure = expect(failed).rejects.toEqual(new ApiFailure(500, undefined, 'test-trace'));
    backend.expectOne(`${base}/tickets`).flush({
      title: 'Internal diagnostics must not be rendered',
      traceId: 'test-trace',
    }, { status: 500, statusText: 'Server Error' });
    await serverFailure;
  });
});
