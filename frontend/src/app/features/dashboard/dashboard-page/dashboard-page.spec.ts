import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { appConfig } from '../../../app.config';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiEndpoints } from '../../../core/http/api-endpoints';
import { TicketList } from '../../tickets/ticket-list/ticket-list';
import { DashboardSummary } from '../models/dashboard-summary';
import { DashboardPage } from './dashboard-page';

const summary: DashboardSummary = {
  total: 54,
  activeCritical: 4,
  byStatus: { Open: 20, InProgress: 12, Resolved: 8, Closed: 14 },
  byPriority: { Low: 12, Medium: 14, High: 20, Critical: 8 },
  recentTickets: [{
    id: 77, title: 'Ticket reciente del solicitante', priority: 'Critical', status: 'Open',
    createdAt: '2026-12-10T12:00:00Z',
  }],
};

describe('Dashboard API rendering', () => {
  let backend: HttpTestingController;
  let api: ApiEndpoints;
  let session: AuthSession;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    backend = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiEndpoints);
    session = TestBed.inject(AuthSession);
    session.establish({ accessToken: 'requester', expiresAt: new Date(Date.now() + 60_000).toISOString() }, {
      id: 'requester', displayName: 'Solicitante', role: 'Requester',
    });
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => backend.verify());

  it('renders the unpaginated API totals, distributions and recent tickets after a retry', async () => {
    await harness.navigateByUrl('/dashboard', DashboardPage);
    backend.expectOne({ method: 'GET', url: api.dashboard })
      .flush({ traceId: 'dashboard-diagnostic' }, { status: 503, statusText: 'Unavailable' });
    harness.detectChanges();
    const page = harness.routeNativeElement!;
    expect(page.querySelector('[role="alert"]')?.textContent).toContain('dashboard-diagnostic');
    const retry = page.querySelector<HTMLButtonElement>('.view-state button')!;
    retry.focus();
    retry.click();
    expect(document.activeElement).toBe(page.querySelector('#dashboard-title'));
    backend.expectOne({ method: 'GET', url: api.dashboard }).flush(summary);
    harness.detectChanges();

    expect(page.querySelector('#dashboard-total')?.textContent).toContain('54');
    expect(page.querySelector('#dashboard-active-critical')?.textContent).toContain('4');
    expect(page.querySelector('[data-status="Resolved"]')?.getAttribute('value')).toBe('8');
    expect(page.querySelector('[data-priority="Medium"]')?.getAttribute('value')).toBe('14');
    expect(page.querySelector('.ticket-link')?.getAttribute('href')).toBe('/tickets/77');
    backend.expectNone(request => request.url.startsWith(api.tickets));
  });

  it('clears the previous view on a session change and loads a separate empty support view', async () => {
    await harness.navigateByUrl('/dashboard', DashboardPage);
    backend.expectOne(api.dashboard).flush(summary);
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Ticket reciente del solicitante');

    session.establish({ accessToken: 'support', expiresAt: new Date(Date.now() + 60_000).toISOString() }, {
      id: 'support', displayName: 'Soporte', role: 'Support',
    });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).not.toContain('Ticket reciente del solicitante');
    expect(harness.routeNativeElement?.querySelector('#dashboard-total')).toBeNull();

    await harness.navigateByUrl('/tickets', TicketList);
    const assigned = backend.expectOne(`${api.tickets}?page=1&pageSize=20`);
    expect(assigned.request.headers.get('Authorization')).toBe('Bearer support');
    assigned.flush({ items: [], page: 1, pageSize: 20, total: 0 });
    harness.detectChanges();
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain('Tickets asignados');
    expect(harness.routeNativeElement?.querySelector('a[href="/tickets/new"]')).toBeNull();

    await harness.navigateByUrl('/dashboard', DashboardPage);
    backend.expectOne(api.dashboard).flush({
      total: 0, activeCritical: 0, recentTickets: [],
      byStatus: { Open: 0, InProgress: 0, Resolved: 0, Closed: 0 },
      byPriority: { Low: 0, Medium: 0, High: 0, Critical: 0 },
    });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Aún no tienes tickets asignados');
    expect(harness.routeNativeElement?.querySelector('#dashboard-total')?.textContent).toContain('0');
  });

  it('shows a contextual 404 notice and keeps retry available without exposing technical data', async () => {
    await harness.navigateByUrl('/dashboard', DashboardPage);
    backend.expectOne({ method: 'GET', url: api.dashboard })
      .flush({ traceId: 'private-dashboard-trace' }, { status: 404, statusText: 'Not Found' });
    harness.detectChanges();
    const page = harness.routeNativeElement!;
    expect(page.querySelector('[aria-live="assertive"] strong')?.textContent).toBe('No pudimos abrir el resumen');
    expect(page.textContent).not.toContain('private-dashboard-trace');
    page.querySelector<HTMLButtonElement>('.view-state button')!.click();
    backend.expectOne({ method: 'GET', url: api.dashboard }).flush(summary);
    harness.detectChanges();
    expect(page.querySelector('[aria-live="assertive"] .context-toast')).toBeNull();
    expect(page.querySelector('#dashboard-total')?.textContent).toContain('54');
  });
});
