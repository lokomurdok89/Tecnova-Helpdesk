import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { ApiEndpoints } from '../../core/http/api-endpoints';
import { TicketWriteRequest } from './models/ticket-write-request';
import { TicketsService } from './tickets-service';

describe('TicketsService HTTP contract', () => {
  let api: ApiEndpoints;
  let backend: HttpTestingController;
  let tickets: TicketsService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(ApiEndpoints);
    backend = TestBed.inject(HttpTestingController);
    tickets = TestBed.inject(TicketsService);
  });

  afterEach(() => backend.verify());

  it('sends the combined filters, escaped search and server pagination', () => {
    tickets.list({ q: 'pantalla & wifi', status: 'Resolved', priority: 'High', page: 2, pageSize: 20 }).subscribe();

    const request = backend.expectOne(request => request.url === api.tickets);
    expect(request.request.method).toBe('GET');
    expect(request.request.urlWithParams).toBe(`${api.tickets}?page=2&pageSize=20&q=pantalla%20%26%20wifi&status=Resolved&priority=High`);
    request.flush({ items: [], page: 2, pageSize: 20, total: 0 });
  });

  it('omits empty filters without changing default page semantics', () => {
    tickets.list({ q: '', status: '', priority: '', page: 1, pageSize: 20 }).subscribe();
    backend.expectOne(`${api.tickets}?page=1&pageSize=20`).flush({ items: [], page: 1, pageSize: 20, total: 0 });
  });

  it('uses exact mutation methods and rejects overposting by construction', () => {
    const input = { title: 'Original title', description: 'A valid description', priority: 'Critical' } as const;
    const clientObject: TicketWriteRequest & { createdBy: string; status: string } = {
      ...input, createdBy: 'not-client-controlled', status: 'Closed',
    };

    tickets.create(clientObject).subscribe();
    const create = backend.expectOne({ method: 'POST', url: api.tickets });
    expect(create.request.body).toEqual(input);
    create.flush({}, { status: 201, statusText: 'Created' });

    const ticketUrl = `${api.tickets}/21`;
    tickets.detail(21).subscribe();
    backend.expectOne({ method: 'GET', url: ticketUrl }).flush({});

    tickets.update(21, clientObject).subscribe();
    const update = backend.expectOne({ method: 'PUT', url: ticketUrl });
    expect(update.request.body).toEqual(input);
    update.flush({});

    tickets.changeStatus(21, 'Closed').subscribe();
    const change = backend.expectOne({ method: 'PATCH', url: `${ticketUrl}/status` });
    expect(change.request.body).toEqual({ status: 'Closed' });
    change.flush({});
  });
});
