import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { appConfig } from '../../../app.config';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiEndpoints } from '../../../core/http/api-endpoints';
import { TicketForm } from './ticket-form';

const draft = { title: 'Equipo sin audio', description: 'El equipo no reproduce sonidos.', priority: 'High' };

describe('TicketForm mutation boundaries', () => {
  let harness: RouterTestingHarness;
  let backend: HttpTestingController;
  let api: ApiEndpoints;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    backend = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiEndpoints);
    TestBed.inject(AuthSession).establish({
      accessToken: 'test-token', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    }, { id: 'test-user', displayName: 'Solicitante', role: 'Requester' });
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/tickets/new', TicketForm);
  });

  afterEach(() => backend.verify());

  function element<T extends HTMLElement>(selector: string): T {
    const match = harness.routeNativeElement?.querySelector<T>(selector);
    if (!match) {
      throw new Error(`Missing element: ${selector}`);
    }
    return match;
  }

  function controls() {
    return {
      title: element<HTMLInputElement>('#ticket-title'),
      description: element<HTMLTextAreaElement>('#ticket-description'),
      priority: element<HTMLSelectElement>('#ticket-priority'),
    };
  }

  function fillDraft(): void {
    const fields = controls();
    for (const field of ['title', 'description', 'priority'] as const) {
      const control = fields[field];
      control.value = draft[field];
      control.dispatchEvent(new Event(field === 'priority' ? 'change' : 'input', { bubbles: true }));
    }
    harness.detectChanges();
  }

  function submit(): void {
    element('form').dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    harness.detectChanges();
  }

  it.each(['cancelled', 'rejected'])('does not submit again after a 201, with navigation pending then %s', async outcome => {
    let settleNavigation = () => {};
    const pendingNavigation = new Promise<boolean>((resolve, reject) => {
      settleNavigation = () => outcome === 'cancelled' ? resolve(false) : reject(new Error('Navigation failed'));
    });
    const navigation = vi.spyOn(TestBed.inject(Router), 'navigate').mockReturnValue(pendingNavigation);

    fillDraft();
    controls().title.focus();
    submit();
    const request = backend.expectOne({ method: 'POST', url: api.tickets });
    expect(request.request.body).toEqual(draft);
    expect(Object.values(controls()).every(control => control.disabled)).toBe(true);
    submit();
    backend.expectNone({ method: 'POST', url: api.tickets });

    request.flush({ id: 14 }, { status: 201, statusText: 'Created' });
    harness.detectChanges();
    expect(navigation).toHaveBeenCalledOnce();
    expect(Object.values(controls()).every(control => control.disabled)).toBe(true);
    expect(document.activeElement?.textContent).toContain('El ticket se guardó correctamente.');
    submit();
    backend.expectNone({ method: 'POST', url: api.tickets });

    settleNavigation();
    await pendingNavigation.catch(() => undefined);
    harness.detectChanges();
    expect(element('.form-actions a').textContent?.trim()).toBe('Ver ticket');
    expect(element('.form-actions a').getAttribute('href')).toBe('/tickets/14');
    submit();
    backend.expectNone({ method: 'POST', url: api.tickets });
    expect(navigation).toHaveBeenCalledOnce();
  });

  it('re-enables the unchanged draft after a recoverable HTTP failure', () => {
    fillDraft();
    submit();
    backend.expectOne({ method: 'POST', url: api.tickets }).flush({}, { status: 503, statusText: 'Unavailable' });
    harness.detectChanges();

    const fields = controls();
    expect(Object.values(fields).every(control => !control.disabled)).toBe(true);
    expect({ title: fields.title.value, description: fields.description.value, priority: fields.priority.value }).toEqual(draft);
    expect(element('[role="alert"]').textContent).toContain('No se pudo completar la solicitud.');
    submit();
    const retry = backend.expectOne({ method: 'POST', url: api.tickets });
    expect(retry.request.body).toEqual(draft);
    retry.flush({}, { status: 503, statusText: 'Unavailable' });
  });

  it('keeps the draft when creating is temporarily unavailable with a 404', () => {
    fillDraft();
    submit();
    backend.expectOne({ method: 'POST', url: api.tickets }).flush(
      { traceId: 'create-trace' }, { status: 404, statusText: 'Not Found' },
    );
    harness.detectChanges();
    expect(element('app-context-toast [aria-live="assertive"] .context-toast').textContent)
      .toContain('Tu borrador sigue aquí.');
    expect(harness.routeNativeElement?.textContent).not.toContain('create-trace');
    expect(controls().title.value).toBe(draft.title);
    expect(controls().title.disabled).toBe(false);
  });

  it.each(['load', 'save'])('offers the inbox instead of the missing ticket after a 404 on edit %s', async stage => {
    await harness.navigateByUrl('/tickets/14/edit', TicketForm);
    const url = `${api.tickets}/14`;
    const detail = backend.expectOne({ method: 'GET', url });
    const body = { traceId: 'private-edit-trace' };
    const notFound = { status: 404, statusText: 'Not Found' };
    if (stage === 'load') {
      detail.flush(body, notFound);
    } else {
      detail.flush(draft);
      harness.detectChanges();
      controls().title.focus();
      submit();
      backend.expectOne({ method: 'PUT', url }).flush(body, notFound);
    }
    harness.detectChanges();
    const notice = element('app-context-toast [aria-live="assertive"]');
    expect(notice.querySelector('strong')?.textContent).toBe('Ticket no encontrado');
    expect(notice.textContent).toContain('Vuelve a la bandeja para buscar otro ticket.');
    expect(harness.routeNativeElement?.textContent).not.toContain('private-edit-trace');
    expect(harness.routeNativeElement?.querySelector('form')).toBeNull();
    const backLink = element('a.back-link');
    expect(backLink.getAttribute('href')).toBe('/tickets');
    if (stage === 'save') {
      expect(document.activeElement).toBe(backLink);
    }
  });
});
