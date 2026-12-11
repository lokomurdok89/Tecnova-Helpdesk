import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { appConfig } from '../../../app.config';
import { AuthSession } from '../../../core/auth/auth-session';
import { SessionUser } from '../../../core/auth/session-user';
import { ApiEndpoints } from '../../../core/http/api-endpoints';
import { Ticket } from '../models/ticket';
import { TicketCapabilities } from '../models/ticket-capabilities';
import { TicketComment } from '../models/ticket-comment';
import { TicketList } from '../ticket-list/ticket-list';
import { TicketDetail } from './ticket-detail';

const requester: SessionUser = { id: 'requester', displayName: 'Solicitante', role: 'Requester' };
const support: SessionUser = { id: 'support', displayName: 'Soporte', role: 'Support' };
const ticket: Ticket = {
  id: 17, title: 'Impresora no conecta', description: 'El dispositivo no recibe trabajos de impresión.',
  createdBy: requester.id, status: 'Closed', priority: 'High',
  createdAt: '2026-12-10T12:00:00Z', updatedAt: '2026-12-10T12:00:00Z',
};
const ownerCapabilities: TicketCapabilities = {
  assigned: false, canEdit: true, canChangeStatus: true, canManageSupport: true, canComment: true,
};
const historicalComment: TicketComment = {
  id: 1, ticketId: ticket.id, comment: 'Solución documentada por soporte.',
  createdAt: '2026-12-10T12:00:00Z', createdBy: support.id, authorKind: 'Support',
};

describe('Collaborative tickets', () => {
  let backend: HttpTestingController;
  let api: ApiEndpoints;
  let harness: RouterTestingHarness;
  let url: string;
  let comments: string;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    backend = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiEndpoints);
    url = `${api.tickets}/17`;
    comments = `${url}/comments?includeAuthorKind=true`;
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => backend.verify());

  function authenticate(user: SessionUser): void {
    TestBed.inject(AuthSession).establish({
      accessToken: user.id, expiresAt: new Date(Date.now() + 60_000).toISOString(),
    }, user);
  }

  async function open(capabilities: TicketCapabilities, current: Ticket = ticket): Promise<HTMLElement> {
    await harness.navigateByUrl('/tickets/17', TicketDetail);
    backend.expectOne({ method: 'GET', url }).flush(current);
    backend.expectOne({ method: 'GET', url: `${url}/support` }).flush(capabilities);
    backend.expectOne({ method: 'GET', url: comments }).flush([historicalComment]);
    harness.detectChanges();
    return harness.routeNativeElement!;
  }

  it('grants and withdraws access without sending client identity or removing historical authorship', async () => {
    authenticate(requester);
    const page = await open(ownerCapabilities);
    const action = page.querySelector<HTMLButtonElement>('.support-panel button')!;
    action.focus();
    action.click();
    harness.detectChanges();
    action.click();
    const grant = backend.expectOne({ method: 'PUT', url: `${url}/support` });
    expect(grant.request.body).toBeNull();
    expect(action.getAttribute('aria-disabled')).toBe('true');
    grant.flush({}, { status: 409, statusText: 'Conflict' });
    harness.detectChanges();
    expect(page.querySelector('[role="alert"]')?.textContent).toContain('No hay una cuenta de soporte habilitada');
    expect(action.textContent).toContain('Solicitar soporte');
    expect(document.activeElement).toBe(action);

    action.click();
    backend.expectOne({ method: 'PUT', url: `${url}/support` }).flush(
      { title: 'No existe un destinatario único de soporte' }, { status: 409, statusText: 'Conflict' },
    );
    harness.detectChanges();
    expect(page.querySelector('[role="alert"]')?.textContent).toContain('No existe un destinatario único de soporte');
    expect(action.textContent).toContain('Solicitar soporte');

    action.click();
    backend.expectOne({ method: 'PUT', url: `${url}/support` }).flush({ ...ownerCapabilities, assigned: true });
    harness.detectChanges();
    expect(action.textContent).toContain('Retirar acceso');
    action.click();
    const withdraw = backend.expectOne({ method: 'DELETE', url: `${url}/support` });
    expect(withdraw.request.body).toBeNull();
    withdraw.flush(ownerCapabilities);
    harness.detectChanges();
    expect(action.textContent).toContain('Solicitar soporte');
    expect(page.querySelector('.support-panel [role="status"]')?.textContent).toContain('Se retiró el acceso');
    expect(page.querySelector('.comment-support')?.textContent).toContain(historicalComment.comment);
    expect(page.querySelector('.comment-support .comment-byline')?.textContent).toContain('Soporte');
    backend.expectNone(comments);
  });

  it('allows assigned support to comment on a closed ticket and removes visible data when revoked', async () => {
    authenticate(support);
    const page = await open({
      assigned: true, canComment: true, canEdit: false, canChangeStatus: false, canManageSupport: false,
    });
    expect(page.querySelector('.comment-byline')?.textContent).toContain('(tú)');
    expect(page.querySelector('a[href$="/edit"]')).toBeNull();
    expect(page.querySelector('#new-status')).toBeNull();
    expect(page.querySelector('.support-panel button')).toBeNull();

    const textarea = page.querySelector<HTMLTextAreaElement>('#ticket-comment')!;
    textarea.value = 'Seguimiento de soporte.';
    textarea.dispatchEvent(new Event('input', { bubbles: true }));
    harness.detectChanges();
    const publish = page.querySelector<HTMLButtonElement>('app-comment-form button[type="submit"]')!;
    publish.click();
    backend.expectOne({ method: 'POST', url: comments }).flush(
      { traceId: 'denied-trace' }, { status: 403, statusText: 'Forbidden' },
    );
    harness.detectChanges();
    expect(page.querySelector('[role="alert"]')?.textContent).toContain('No tienes permiso');
    expect(textarea.value).toBe('Seguimiento de soporte.');

    publish.click();
    backend.expectOne({ method: 'POST', url: comments }).flush(
      { ...historicalComment, id: 2, comment: textarea.value }, { status: 201, statusText: 'Created' },
    );
    harness.detectChanges();
    expect(page.textContent).toContain('Seguimiento de soporte.');
    expect(textarea.value).toBe('');

    textarea.value = 'Un comentario después del retiro.';
    textarea.dispatchEvent(new Event('input', { bubbles: true }));
    publish.focus();
    publish.click();
    backend.expectOne({ method: 'POST', url: comments }).flush(
      { traceId: 'revoked-comment-trace' }, { status: 404, statusText: 'Not Found' },
    );
    harness.detectChanges();
    expect(page.querySelector('app-context-toast [aria-live="assertive"]')?.textContent).toContain('Ticket no encontrado');
    expect(page.textContent).not.toContain('revoked-comment-trace');
    expect(page.textContent).not.toContain(ticket.title);
    expect(page.textContent).not.toContain(historicalComment.comment);
    expect(page.querySelector('#ticket-comment')).toBeNull();
    expect(document.activeElement).toBe(page.querySelector('a.back-link'));
  });

  it.each([
    { method: 'PUT', segment: 'support' },
    { method: 'PATCH', segment: 'status' },
  ])('shows the same safe notice when $method $segment returns 404', async ({ method, segment }) => {
    authenticate(requester);
    const page = await open(ownerCapabilities, { ...ticket, status: 'Open' });
    if (segment === 'support') {
      page.querySelector<HTMLButtonElement>('.support-panel button')!.click();
    } else {
      const status = page.querySelector<HTMLSelectElement>('#new-status')!;
      status.value = 'InProgress';
      status.dispatchEvent(new Event('change', { bubbles: true }));
      harness.detectChanges();
      page.querySelector<HTMLButtonElement>('.status-panel button[type="submit"]')!.click();
    }
    backend.expectOne({ method, url: `${url}/${segment}` }).flush(
      { traceId: 'private-404-trace' }, { status: 404, statusText: 'Not Found' },
    );
    harness.detectChanges();
    const notice = page.querySelector('app-context-toast [aria-live="assertive"]');
    expect(notice?.querySelector('strong')?.textContent).toBe('Ticket no encontrado');
    expect(notice?.textContent).toContain('Vuelve a la bandeja para buscar otro ticket.');
    expect(page.textContent).not.toContain('private-404-trace');
    expect(page.textContent).not.toContain(ticket.title);
    expect(page.querySelector('a.back-link')?.getAttribute('href')).toBe('/tickets');
  });

  it('serializes support changes and refresh after a status conflict in both directions', async () => {
    authenticate(requester);
    const current: Ticket = { ...ticket, status: 'Open' };
    const page = await open(ownerCapabilities, current);
    const status = page.querySelector<HTMLSelectElement>('#new-status')!;
    status.value = 'InProgress';
    status.dispatchEvent(new Event('change', { bubbles: true }));
    harness.detectChanges();
    page.querySelector<HTMLButtonElement>('.status-panel button[type="submit"]')!.click();
    backend.expectOne({ method: 'PATCH', url: `${url}/status` }).flush({}, { status: 409, statusText: 'Conflict' });
    harness.detectChanges();

    const supportChange = page.querySelector<HTMLButtonElement>('.support-panel button')!;
    const refresh = page.querySelector<HTMLButtonElement>('.status-panel button[type="button"]')!;
    supportChange.click();
    const grant = backend.expectOne({ method: 'PUT', url: `${url}/support` });
    harness.detectChanges();
    expect(refresh.getAttribute('aria-disabled')).toBe('true');
    refresh.click();
    backend.expectNone({ method: 'GET', url });
    backend.expectNone({ method: 'GET', url: `${url}/support` });

    const assigned = { ...ownerCapabilities, assigned: true };
    grant.flush(assigned);
    harness.detectChanges();
    expect(supportChange.textContent).toContain('Retirar acceso');
    expect(refresh.hasAttribute('aria-disabled')).toBe(false);
    refresh.click();
    const readTicket = backend.expectOne({ method: 'GET', url });
    const readSupport = backend.expectOne({ method: 'GET', url: `${url}/support` });
    // The old button can still receive an event before Angular renders the loading view.
    supportChange.click();
    backend.expectNone({ method: 'DELETE', url: `${url}/support` });
    readSupport.flush(assigned);
    readTicket.flush({ ...current, status: 'Resolved' });
    harness.detectChanges();
    expect(page.querySelector('.support-panel button')?.textContent).toContain('Retirar acceso');
  });

  it('does not take focus back into the detail after revocation when the user has left it', async () => {
    authenticate(support);
    const page = await open({
      assigned: true, canComment: true, canEdit: false, canChangeStatus: false, canManageSupport: false,
    });
    const textarea = page.querySelector<HTMLTextAreaElement>('#ticket-comment')!;
    textarea.value = 'Comentario mientras se retira el acceso.';
    textarea.dispatchEvent(new Event('input', { bubbles: true }));
    const publish = page.querySelector<HTMLButtonElement>('app-comment-form button[type="submit"]')!;
    publish.focus();
    publish.click();
    const pending = backend.expectOne({ method: 'POST', url: comments });
    const outside = document.createElement('button');
    document.body.append(outside);
    try {
      outside.focus();
      pending.flush({}, { status: 404, statusText: 'Not Found' });
      harness.detectChanges();
      expect(page.querySelector('#ticket-comment')).toBeNull();
      expect(document.activeElement).toBe(outside);
    } finally {
      outside.remove();
    }
  });

  it('redirects direct support creation or edit to allowed views without attempting a mutation', async () => {
    authenticate(support);
    await harness.navigateByUrl('/tickets/new', TicketList);
    backend.expectOne(`${api.tickets}?page=1&pageSize=20`).flush({ items: [], page: 1, pageSize: 20, total: 0 });
    await harness.navigateByUrl('/tickets/17/edit', TicketDetail);
    const access = backend.expectOne(`${url}/support`);
    backend.expectOne(url).flush({}, { status: 404, statusText: 'Not Found' });
    expect(access.cancelled).toBe(true);
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Ticket no encontrado');
    backend.expectNone(request => request.method !== 'GET');
  });
});
