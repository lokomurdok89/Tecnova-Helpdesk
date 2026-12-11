import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { appConfig } from '../../../app.config';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiEndpoints } from '../../../core/http/api-endpoints';
import { TicketList } from './ticket-list';

const emptyPage = { items: [], page: 1, pageSize: 20, total: 0 };

describe('Ticket list feedback', () => {
  let harness: RouterTestingHarness;
  let backend: HttpTestingController;
  let url: string;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    TestBed.inject(AuthSession).establish({
      accessToken: 'test-token', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    }, { id: 'test-user', displayName: 'Solicitante', role: 'Requester' });
    backend = TestBed.inject(HttpTestingController);
    url = `${TestBed.inject(ApiEndpoints).tickets}?page=1&pageSize=20`;
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/tickets', TicketList);
  });

  afterEach(() => backend.verify());

  it('announces one polite notice for a finished filtered search, not while typing or for an empty inbox', async () => {
    backend.expectOne(url).flush(emptyPage);
    harness.detectChanges();
    const page = harness.routeNativeElement!;
    const polite = page.querySelector('app-context-toast [aria-live="polite"]')!;
    expect(page.textContent).toContain('Aún no tienes tickets');
    expect(polite.textContent?.trim()).toBe('');

    const search = page.querySelector<HTMLInputElement>('#ticket-search')!;
    search.focus();
    for (const text of ['pri', 'prueba']) {
      search.value = text;
      search.dispatchEvent(new Event('input', { bubbles: true }));
      harness.detectChanges();
      expect(polite.textContent?.trim()).toBe('');
    }
    backend.expectNone(`${url}&q=pri`);
    await vi.waitFor(() => backend.expectOne(`${url}&q=prueba`).flush(emptyPage));
    harness.detectChanges();

    expect(polite.querySelector('strong')?.textContent).toBe('No encontramos coincidencias');
    expect(polite.textContent).toContain('Prueba con otro texto o limpia los filtros.');
    expect(page.querySelector('[role="status"]')?.textContent?.trim()).toBe('');
    expect(document.activeElement).toBe(search);

    page.querySelector<HTMLButtonElement>('.filter-clear')!.click();
    await vi.waitFor(() => backend.expectOne(url).flush(emptyPage));
    harness.detectChanges();
    expect(page.querySelector('app-context-toast [aria-live="polite"]')).toBe(polite);
    expect(polite.textContent?.trim()).toBe('');
    expect(page.textContent).toContain('Aún no tienes tickets');
  });

  it('lets the user retry an unavailable inbox without diagnostic data in the notice', () => {
    backend.expectOne(url).flush({ traceId: 'private-list-trace' }, { status: 404, statusText: 'Not Found' });
    harness.detectChanges();
    const page = harness.routeNativeElement!;
    expect(page.querySelector('[aria-live="assertive"] strong')?.textContent).toBe('No pudimos abrir tu bandeja');
    expect(page.textContent).not.toContain('private-list-trace');
    page.querySelector<HTMLButtonElement>('.view-state button')!.click();
    backend.expectOne(url).flush(emptyPage);
    harness.detectChanges();
    expect(page.querySelector('[aria-live="assertive"] .context-toast')).toBeNull();
    expect(page.textContent).toContain('Aún no tienes tickets');
  });
});
