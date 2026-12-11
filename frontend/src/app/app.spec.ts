import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it } from 'vitest';
import { App } from './app';
import { appConfig } from './app.config';
import { AuthSession } from './core/auth/auth-session';
import { ApiEndpoints } from './core/http/api-endpoints';

describe('Helpdesk shell', () => {
  it('focuses main without navigating through the base URL when using the skip link', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const shell: HTMLElement = fixture.nativeElement;
    const skipLink = shell.querySelector<HTMLAnchorElement>('a.skip-link');
    const event = new MouseEvent('click', { bubbles: true, cancelable: true });

    expect(skipLink).not.toBeNull();
    skipLink?.dispatchEvent(event);

    expect(event.defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(shell.querySelector('main#contenido'));
  });

  it('focuses main after routed content disappears without taking focus from the shell', async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const shell: HTMLElement = fixture.nativeElement;
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/login');
    fixture.detectChanges();
    const email = shell.querySelector<HTMLInputElement>('#login-email');
    email?.focus();
    expect(document.activeElement).toBe(email);

    TestBed.inject(AuthSession).establish({
      accessToken: 'test-token', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    }, { id: 'test-user', displayName: 'Solicitante', role: 'Requester' });
    await router.navigateByUrl('/tickets');
    const tickets = TestBed.inject(ApiEndpoints).tickets;
    const backend = TestBed.inject(HttpTestingController);
    backend.expectOne(`${tickets}?page=1&pageSize=20`).flush({ items: [], page: 1, pageSize: 20, total: 0 });
    fixture.detectChanges();
    await fixture.whenStable();
    expect(document.activeElement).toBe(shell.querySelector('main#contenido'));

    const skipLink = shell.querySelector<HTMLAnchorElement>('a.skip-link');
    skipLink?.focus();
    await router.navigateByUrl('/tickets/new');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(document.activeElement).toBe(skipLink);
    backend.verify();
  });
});
