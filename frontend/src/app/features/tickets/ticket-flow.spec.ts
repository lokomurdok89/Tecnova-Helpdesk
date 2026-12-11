import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NavigationEnd, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { filter, firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { appConfig } from '../../app.config';
import { AuthSession } from '../../core/auth/auth-session';
import { SessionUser } from '../../core/auth/session-user';
import { ApiEndpoints } from '../../core/http/api-endpoints';
import { Login } from '../auth/login/login';
import { Ticket } from './models/ticket';
import { TicketCapabilities } from './models/ticket-capabilities';
import { TicketDetail } from './ticket-detail/ticket-detail';
import { TicketForm } from './ticket-form/ticket-form';
import { TicketList } from './ticket-list/ticket-list';

const ticket: Ticket = {
  id: 14,
  title: 'Equipo sin red',
  description: 'No hay acceso a la red desde el equipo de ensayo.',
  priority: 'High',
  status: 'Open',
  createdAt: '2026-12-10T12:00:00Z',
  updatedAt: '2026-12-10T12:00:00Z',
  createdBy: 'test-user',
};

const requester: SessionUser = { id: ticket.createdBy, displayName: 'Solicitante', role: 'Requester' };
const ownerCapabilities: TicketCapabilities = {
  assigned: false, canEdit: true, canChangeStatus: true, canManageSupport: true, canComment: true,
};

describe('Helpdesk routed components', () => {
  let backend: HttpTestingController;
  let api: ApiEndpoints;
  let harness: RouterTestingHarness;
  let session: AuthSession;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    backend = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiEndpoints);
    session = TestBed.inject(AuthSession);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => backend.verify());

  function authenticate(): void {
    session.establish({ accessToken: 'test-token', expiresAt: new Date(Date.now() + 60_000).toISOString() }, requester);
  }

  function element<T extends HTMLElement>(selector: string): T {
    const match = harness.routeNativeElement?.querySelector<T>(selector);
    if (!match) {
      throw new Error(`Missing element: ${selector}`);
    }
    return match;
  }

  function fill(selector: string, value: string): void {
    const control = element<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>(selector);
    control.value = value;
    control.dispatchEvent(new Event(control instanceof HTMLSelectElement ? 'change' : 'input', { bubbles: true }));
    harness.detectChanges();
  }

  function submit(selector = 'form'): void {
    element(selector).dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    harness.detectChanges();
  }

  function nextNavigation(): Promise<NavigationEnd> {
    return firstValueFrom(TestBed.inject(Router).events.pipe(filter(event => event instanceof NavigationEnd)));
  }

  function loadDetail(url: string, item: Ticket): void {
    backend.expectOne({ method: 'GET', url }).flush(item);
    backend.expectOne({ method: 'GET', url: `${url}/support` }).flush(ownerCapabilities);
    backend.expectOne({ method: 'GET', url: `${url}/comments?includeAuthorKind=true` }).flush([]);
    harness.detectChanges();
  }

  it('guards direct navigation, validates login and handles rejected credentials in place', async () => {
    await harness.navigateByUrl('/tickets/14', Login);
    expect(TestBed.inject(Router).url).toBe('/login');
    submit();
    expect(element('#login-email').getAttribute('aria-invalid')).toBe('true');
    backend.expectNone(api.login);

    fill('#login-email', 'person@example.test');
    fill('#login-password', 'test-password');
    const password = element<HTMLInputElement>('#login-password');
    expect(password.type).toBe('password');
    element<HTMLButtonElement>('#login-password-toggle').click();
    harness.detectChanges();
    expect(password.type).toBe('text');
    expect(password.value).toBe('test-password');
    backend.expectNone(api.login);
    element<HTMLButtonElement>('#login-password-toggle').click();
    harness.detectChanges();
    expect(password.type).toBe('password');
    submit();
    backend.expectOne(api.login).flush(
      { title: 'Información privada de la cuenta', traceId: 'login-test-trace' },
      { status: 401, statusText: 'Unauthorized' },
    );
    harness.detectChanges();
    expect(element('app-context-toast [aria-live="assertive"]').textContent?.trim()).toBe('Correo o contraseña incorrectos');

    submit();
    const navigation = nextNavigation();
    backend.expectOne(api.login).flush({
      accessToken: 'test-token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    backend.expectOne({ method: 'GET', url: api.session }).flush(requester);
    expect((await navigation).urlAfterRedirects).toBe('/dashboard');
    backend.expectOne({ method: 'GET', url: api.dashboard }).flush({
      total: 0, activeCritical: 0, recentTickets: [],
      byStatus: { Open: 0, InProgress: 0, Resolved: 0, Closed: 0 },
      byPriority: { Low: 0, Medium: 0, High: 0, Critical: 0 },
    });
    await harness.navigateByUrl('/tickets', TicketList);
    backend.expectOne(`${api.tickets}?page=1&pageSize=20`).flush({ items: [], page: 1, pageSize: 20, total: 0 });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Aún no tienes tickets');

    const logoutNavigation = nextNavigation();
    session.logout();
    expect((await logoutNavigation).urlAfterRedirects).toBe('/login');
    expect(session.getAccessToken()).toBeNull();
  });

  it('accepts only the configured non-email alias and uses the role returned by the server', async () => {
    await harness.navigateByUrl('/login', Login);
    fill('#login-email', 'another.alias');
    fill('#login-password', 'test-password');
    submit();
    expect(element('#login-email').getAttribute('aria-invalid')).toBe('true');
    backend.expectNone(api.login);

    fill('#login-email', 'demo.support');
    submit();
    const navigation = nextNavigation();
    const login = backend.expectOne({ method: 'POST', url: api.login });
    expect(login.request.body).toEqual({ email: 'demo.support', password: 'test-password' });
    login.flush({ accessToken: 'support-token', expiresAt: new Date(Date.now() + 60_000).toISOString() });
    const profile = backend.expectOne({ method: 'GET', url: api.session });
    expect(profile.request.headers.get('Authorization')).toBe('Bearer support-token');
    profile.flush({ id: 'support', displayName: 'Agente de Soporte', role: 'Support' });
    expect((await navigation).urlAfterRedirects).toBe('/dashboard');
    expect(session.user()?.role).toBe('Support');
    backend.expectOne(api.dashboard).flush({
      total: 0, activeCritical: 0, recentTickets: [],
      byStatus: { Open: 0, InProgress: 0, Resolved: 0, Closed: 0 },
      byPriority: { Low: 0, Medium: 0, High: 0, Critical: 0 },
    });
  });

  it('pages on the server and cancels stale requests when combined filters change', async () => {
    authenticate();
    await harness.navigateByUrl('/tickets', TicketList);
    backend.expectOne(`${api.tickets}?page=1&pageSize=20`).flush({ items: [ticket], page: 1, pageSize: 20, total: 31 });
    harness.detectChanges();
    const next = [...(harness.routeNativeElement?.querySelectorAll<HTMLButtonElement>('button') ?? [])]
      .find(button => button.textContent?.includes('Siguiente'));
    expect(next).toBeDefined();
    next?.click();
    expect(document.activeElement?.id).toBe('results-heading');
    const stale = backend.expectOne(`${api.tickets}?page=2&pageSize=20`);

    fill('#ticket-search', 'red');
    expect(stale.cancelled).toBe(true);
    await vi.waitFor(() => {
      backend.expectOne(`${api.tickets}?page=1&pageSize=20&q=red`).flush({
        items: [], page: 1, pageSize: 20, total: 0,
      });
    });

    fill('#filter-status', 'Open');
    const filtered = backend.expectOne(`${api.tickets}?page=1&pageSize=20&q=red&status=Open`);
    filtered.flush({}, { status: 503, statusText: 'Unavailable' });
    harness.detectChanges();
    expect(element('[role="alert"]').textContent).toContain('No se pudieron cargar los tickets');
    element<HTMLButtonElement>('.view-state button').click();
    backend.expectOne(`${api.tickets}?page=1&pageSize=20&q=red&status=Open`).flush({
      items: [ticket], page: 1, pageSize: 20, total: 1,
    });
    harness.detectChanges();
    expect(element('.ticket-link').textContent).toContain(ticket.title);
  });

  it('shows client and server validation, then creates, edits and shows the final detail', async () => {
    authenticate();
    await harness.navigateByUrl('/tickets/new', TicketForm);
    submit();
    backend.expectNone(api.tickets);
    expect(element('#ticket-title').getAttribute('aria-invalid')).toBe('true');

    fill('#ticket-title', ticket.title);
    fill('#ticket-description', ticket.description);
    fill('#ticket-priority', ticket.priority);
    submit();
    backend.expectOne({ method: 'POST', url: api.tickets }).flush({
      errors: { title: ['Valida el título.'] },
      traceId: 'form-trace',
    }, { status: 400, statusText: 'Bad Request' });
    harness.detectChanges();
    expect(element('#title-error').textContent).toContain('Valida el título.');
    expect(element('[role="alert"]').textContent).toContain('form-trace');

    submit();
    const created = nextNavigation();
    const create = backend.expectOne({ method: 'POST', url: api.tickets });
    expect(create.request.body).toEqual({ title: ticket.title, description: ticket.description, priority: ticket.priority });
    create.flush(ticket, { status: 201, statusText: 'Created' });
    expect((await created).urlAfterRedirects).toBe('/tickets/14');
    const url = `${api.tickets}/14`;
    loadDetail(url, ticket);
    expect(harness.routeNativeElement?.textContent).toContain('El ticket se creó correctamente.');

    await harness.navigateByUrl('/tickets/14/edit', TicketForm);
    backend.expectOne({ method: 'GET', url }).flush(ticket);
    harness.detectChanges();
    expect(element<HTMLInputElement>('#ticket-title').value).toBe(ticket.title);
    const edited = { ...ticket, title: 'Equipo con red intermitente' };
    fill('#ticket-title', edited.title);
    submit();
    const updated = nextNavigation();
    backend.expectOne({ method: 'PUT', url }).flush(edited);
    await updated;
    loadDetail(url, edited);
    expect(element('h1').textContent).toContain(edited.title);
    expect(harness.routeNativeElement?.textContent).toContain('Los cambios del ticket se guardaron.');
  });

  it('refreshes the ticket after a status conflict and allows a valid advance', async () => {
    authenticate();
    await harness.navigateByUrl('/tickets/14', TicketDetail);
    const url = `${api.tickets}/14`;
    loadDetail(url, ticket);

    fill('#new-status', 'InProgress');
    fill('#ticket-comment', 'Borrador al actualizar estado');
    submit('.status-panel form');
    backend.expectOne({ method: 'PATCH', url: `${url}/status` }).flush({}, { status: 409, statusText: 'Conflict' });
    harness.detectChanges();
    expect(element('[role="alert"]').textContent).toContain('ya no es válido');

    const refresh = [...(harness.routeNativeElement?.querySelectorAll<HTMLButtonElement>('.status-panel button') ?? [])]
      .find(button => button.textContent?.trim() === 'Actualizar datos del ticket');
    expect(refresh).toBeDefined();
    refresh?.click();
    backend.expectOne(url).flush({ ...ticket, status: 'InProgress' });
    backend.expectOne(`${url}/support`).flush(ownerCapabilities);
    harness.detectChanges();
    backend.expectNone(`${url}/comments?includeAuthorKind=true`);
    expect(element<HTMLTextAreaElement>('#ticket-comment').value).toBe('Borrador al actualizar estado');
    fill('#new-status', 'Closed');
    element<HTMLSelectElement>('#new-status').focus();
    submit('.status-panel form');
    const patch = backend.expectOne({ method: 'PATCH', url: `${url}/status` });
    expect(patch.request.body).toEqual({ status: 'Closed' });
    patch.flush({ ...ticket, status: 'Closed' });
    harness.detectChanges();

    expect(harness.routeNativeElement?.querySelector('#new-status')).toBeNull();
    expect(harness.routeNativeElement?.textContent).toContain('El estado del ticket se actualizó.');
    expect(document.activeElement).toBe(element('#status-heading'));
    expect(element<HTMLTextAreaElement>('#ticket-comment').value).toBe('Borrador al actualizar estado');
  });

  it('does not take focus from a link focused while status is being saved', async () => {
    authenticate();
    await harness.navigateByUrl('/tickets/14', TicketDetail);
    const url = `${api.tickets}/14`;
    loadDetail(url, ticket);

    fill('#new-status', 'Closed');
    element<HTMLSelectElement>('#new-status').focus();
    submit('.status-panel form');
    const backLink = element<HTMLAnchorElement>('a.back-link');
    backLink.focus();

    backend.expectOne({ method: 'PATCH', url: `${url}/status` }).flush({ ...ticket, status: 'Closed' });
    harness.detectChanges();
    expect(document.activeElement).toBe(backLink);
  });

  it('shows the same not-found UI for an API 404 and an invalid route ID', async () => {
    authenticate();
    await harness.navigateByUrl('/tickets/14', TicketDetail);
    const capabilities = backend.expectOne(`${api.tickets}/14/support`);
    backend.expectOne(`${api.tickets}/14`).flush(
      { title: 'Respuesta interna privada', traceId: 'not-found-trace' }, { status: 404, statusText: 'Not Found' },
    );
    expect(capabilities.cancelled).toBe(true);
    harness.detectChanges();
    backend.expectNone(`${api.tickets}/14/comments?includeAuthorKind=true`);
    const toast = element('app-context-toast [aria-live="assertive"]');
    expect(toast.querySelector('strong')?.textContent).toBe('Ticket no encontrado');
    expect(toast.textContent).toContain('Vuelve a la bandeja para buscar otro ticket.');
    const deniedMessage = toast.textContent;
    expect(harness.routeNativeElement?.textContent).not.toContain('not-found-trace');
    expect(harness.routeNativeElement?.textContent).not.toContain('Respuesta interna privada');

    await harness.navigateByUrl('/tickets/not-a-number', TicketDetail);
    backend.expectNone(request => request.url.startsWith(api.tickets));
    expect(element('app-context-toast [aria-live="assertive"]').textContent).toBe(deniedMessage);
  });
});
