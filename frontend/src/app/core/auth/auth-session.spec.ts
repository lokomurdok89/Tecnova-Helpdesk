import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { authGuard } from './auth-guard';
import { AuthSession } from './auth-session';
import { guestGuard } from './guest-guard';
import { SessionUser } from './session-user';

const requester: SessionUser = { id: 'test-user', displayName: 'Solicitante', role: 'Requester' };

describe('AuthSession', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  afterEach(() => vi.useRealTimers());

  it('clears the in-memory token and redirects when it expires', () => {
    const session = TestBed.inject(AuthSession);
    session.establish({ accessToken: 'test-token', expiresAt: new Date(Date.now() + 1_000).toISOString() }, requester);
    expect(session.isAuthenticated()).toBe(true);
    expect(session.user()).toBe(requester);

    vi.advanceTimersByTime(1_000);

    expect(session.isAuthenticated()).toBe(false);
    expect(session.getAccessToken()).toBeNull();
    expect(session.user()).toBeNull();
    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/login', { replaceUrl: true });
  });

  it('does not invalidate a replacement session for a response to an earlier token', () => {
    const session = TestBed.inject(AuthSession);
    const expiresAt = new Date(Date.now() + 1_000).toISOString();
    session.establish({ accessToken: 'old-token', expiresAt }, requester);
    session.establish({ accessToken: 'new-token', expiresAt }, requester);

    session.rejectAuthorization('Bearer old-token');
    expect(session.getAccessToken()).toBe('new-token');
    expect(TestBed.inject(Router).navigateByUrl).not.toHaveBeenCalled();

    session.rejectAuthorization('Bearer new-token');
    expect(session.isAuthenticated()).toBe(false);
    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledOnce();
  });

  it.each([
    { guard: authGuard, expected: '/login', route: 'protected' },
    { guard: guestGuard, expected: 'true', route: 'guest' },
  ])('checks fresh expiry in a $route guard even if the timer has not run', ({ guard, expected }) => {
    const session = TestBed.inject(AuthSession);
    const router = TestBed.inject(Router);
    session.establish({ accessToken: 'test-token', expiresAt: new Date(Date.now() + 1_000).toISOString() }, requester);
    expect(session.isAuthenticated()).toBe(true);

    vi.setSystemTime(Date.now() + 1_001);
    expect(session.isAuthenticated()).toBe(true);
    const decision = TestBed.runInInjectionContext(() => guard(new ActivatedRouteSnapshot(), router.routerState.snapshot));
    expect(String(decision)).toBe(expected);
    expect(session.getAccessToken()).toBeNull();
    expect(session.user()).toBeNull();
    expect(session.isAuthenticated()).toBe(false);
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });
});
