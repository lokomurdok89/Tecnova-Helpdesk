import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { appConfig } from '../../../app.config';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiEndpoints } from '../../../core/http/api-endpoints';
import { Ticket } from '../models/ticket';
import { TicketComment } from '../models/ticket-comment';
import { TicketDetail } from './ticket-detail';

const ticket: Ticket = {
  id: 14,
  title: 'Equipo sin red',
  description: 'No hay acceso desde el equipo de ensayo.',
  priority: 'High',
  status: 'Closed',
  createdAt: '2026-12-10T12:00:00Z',
  updatedAt: '2026-12-10T12:00:00Z',
  createdBy: 'test-user',
};

const existingComment: TicketComment = {
  id: 4,
  ticketId: ticket.id,
  comment: 'Texto previo registrado.',
  createdAt: '2026-12-10T12:01:00Z',
  createdBy: ticket.createdBy,
  authorKind: 'Requester',
};

describe('Ticket comments in the routed detail', () => {
  let backend: HttpTestingController;
  let api: ApiEndpoints;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    backend = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiEndpoints);
    TestBed.inject(AuthSession).establish({
      accessToken: 'test-token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    }, { id: ticket.createdBy, displayName: 'Solicitante', role: 'Requester' });
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => backend.verify());

  async function open(item = ticket): Promise<string> {
    await harness.navigateByUrl(`/tickets/${item.id}`, TicketDetail);
    const url = `${api.tickets}/${item.id}`;
    const commentsUrl = `${url}/comments?includeAuthorKind=true`;
    backend.expectNone(commentsUrl);
    backend.expectOne({ method: 'GET', url }).flush(item);
    backend.expectNone(commentsUrl);
    backend.expectOne({ method: 'GET', url: `${url}/support` }).flush({
      assigned: false, canEdit: true, canChangeStatus: true, canManageSupport: true, canComment: true,
    });
    harness.detectChanges();
    return commentsUrl;
  }

  function element<T extends HTMLElement>(selector: string): T {
    const match = harness.routeNativeElement?.querySelector<T>(selector);
    if (!match) {
      throw new Error(`Missing element: ${selector}`);
    }
    return match;
  }

  function fill(value: string): void {
    const textarea = element<HTMLTextAreaElement>('#ticket-comment');
    textarea.value = value;
    textarea.dispatchEvent(new Event('input', { bubbles: true }));
    harness.detectChanges();
  }

  function submit(): void {
    element('form[aria-label="Agregar comentario"]').dispatchEvent(
      new Event('submit', { bubbles: true, cancelable: true }),
    );
    harness.detectChanges();
  }

  function publishButton(): HTMLButtonElement {
    return element('form[aria-label="Agregar comentario"] button[type="submit"]');
  }

  it('shows loading, preserves the draft after a GET failure and retries only the conversation', async () => {
    const url = await open();
    const pending = backend.expectOne({ method: 'GET', url });
    const panel = '[aria-labelledby="comments-heading"]';
    const readStatus = element(`${panel} app-comment-thread [role="status"]`);
    expect(readStatus.textContent).toContain('Cargando comentarios');
    fill('No perder el borrador');
    submit();
    backend.expectNone({ method: 'POST', url });
    pending.flush({ traceId: 'comments-test-trace' }, { status: 503, statusText: 'Unavailable' });
    harness.detectChanges();
    expect(element(`${panel} [role="alert"]`).textContent).toContain('comments-test-trace');

    const retry = element<HTMLButtonElement>(`${panel} button[type="button"]`);
    retry.focus();
    retry.click();
    harness.detectChanges();
    expect(document.activeElement).toBe(element('#comments-heading'));
    backend.expectNone({ method: 'GET', url: `${api.tickets}/14` });
    backend.expectOne({ method: 'GET', url }).flush([]);
    harness.detectChanges();
    expect(element(`${panel} app-comment-thread [role="status"]`)).toBe(readStatus);
    expect(readStatus.textContent?.trim()).toBe('Aún no hay comentarios.');
    expect(element(panel).textContent?.match(/Aún no hay comentarios\./g)).toHaveLength(1);
    expect(element<HTMLTextAreaElement>('#ticket-comment').value).toBe('No perder el borrador');
  });

  it('validates locally, preserves a rejected draft and adds the submitted comment once to a closed ticket', async () => {
    const url = await open();
    backend.expectOne({ method: 'GET', url }).flush([existingComment]);
    harness.detectChanges();

    for (const invalid of ['', '   ', 'x', 'x'.repeat(1001)]) {
      fill(invalid);
      submit();
      expect(element('#ticket-comment').getAttribute('aria-invalid')).toBe('true');
      backend.expectNone({ method: 'POST', url });
    }

    const publish = publishButton();
    fill('Sí');
    publish.focus();
    publish.click();
    harness.detectChanges();
    expect(document.activeElement).toBe(publish);
    expect(publish.disabled).toBe(false);
    expect(publish.getAttribute('aria-disabled')).toBe('true');
    const first = backend.expectOne({ method: 'POST', url });
    expect(first.request.body).toEqual({ comment: 'Sí' });
    expect(first.request.headers.get('Authorization')).toBe('Bearer test-token');
    first.flush({ errors: { comment: ['Valida este comentario.'] } }, { status: 400, statusText: 'Bad Request' });
    harness.detectChanges();
    expect(document.activeElement).toBe(publish);
    expect(publish.hasAttribute('aria-disabled')).toBe(false);
    expect(element('#ticket-comment-error').textContent).toContain('Valida este comentario.');
    expect(element<HTMLTextAreaElement>('#ticket-comment').value).toBe('Sí');

    const draft = 'Comentario de prueba '.padEnd(1000, 'x');
    fill(draft);
    publish.click();
    harness.detectChanges();
    expect(element<HTMLTextAreaElement>('#ticket-comment').readOnly).toBe(true);
    expect(document.activeElement).toBe(publish);
    publish.click();
    const post = backend.expectOne({ method: 'POST', url });
    expect(post.request.body).toEqual({ comment: draft });
    post.flush({ ...existingComment, id: 5, comment: draft }, { status: 201, statusText: 'Created' });
    harness.detectChanges();

    const conversation = element('[aria-labelledby="comments-heading"]').textContent ?? '';
    expect(conversation.indexOf(existingComment.comment)).toBeGreaterThanOrEqual(0);
    expect(conversation.indexOf(draft)).toBeGreaterThan(conversation.indexOf(existingComment.comment));
    expect(conversation.split(draft)).toHaveLength(2);
    expect(conversation).toContain('El comentario se publicó correctamente.');
    expect(element<HTMLTextAreaElement>('#ticket-comment').value).toBe('');
    expect(document.activeElement).toBe(publish);
    expect(publish.hasAttribute('aria-disabled')).toBe(false);
    submit();
    backend.expectNone(url);
  });

  it('does not restore focus to Publish when the user moves away during a POST', async () => {
    const url = await open();
    backend.expectOne({ method: 'GET', url }).flush([]);
    harness.detectChanges();

    fill(existingComment.comment);
    const publish = publishButton();
    publish.focus();
    publish.click();
    const pending = backend.expectOne({ method: 'POST', url });
    harness.detectChanges();
    const otherControl = element<HTMLElement>('a.back-link');
    otherControl.focus();
    pending.flush(existingComment, { status: 201, statusText: 'Created' });
    harness.detectChanges();

    expect(document.activeElement).toBe(otherControl);
  });

  it('cancels GET and POST on ticket changes and never shows a previous conversation', async () => {
    const first = await open();
    const staleRead = backend.expectOne({ method: 'GET', url: first });

    const second = await open({ ...ticket, id: 15 });
    expect(staleRead.cancelled).toBe(true);
    backend.expectOne({ method: 'GET', url: second }).flush([{ ...existingComment, ticketId: 15 }]);
    harness.detectChanges();
    fill('Envío pendiente de otro ticket');
    submit();
    const staleWrite = backend.expectOne({ method: 'POST', url: second });

    const third = await open({ ...ticket, id: 16 });
    expect(staleWrite.cancelled).toBe(true);
    backend.expectOne({ method: 'GET', url: third }).flush([]);
    harness.detectChanges();
    expect(element<HTMLTextAreaElement>('#ticket-comment').value).toBe('');
    expect(element('[aria-labelledby="comments-heading"]').textContent).not.toContain(existingComment.comment);
  });
});
