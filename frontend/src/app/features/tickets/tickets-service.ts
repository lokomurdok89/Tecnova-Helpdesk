import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiEndpoints } from '../../core/http/api-endpoints';
import { Ticket } from './models/ticket';
import { TicketCapabilities } from './models/ticket-capabilities';
import { TicketComment } from './models/ticket-comment';
import { TicketPage } from './models/ticket-page';
import { TicketQuery } from './models/ticket-query';
import { TicketStatus } from './models/ticket-status';
import { TicketWriteRequest } from './models/ticket-write-request';

const commentParams = new HttpParams().set('includeAuthorKind', true);

@Injectable({ providedIn: 'root' })
export class TicketsService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiEndpoints);

  list({ q, status, priority, page, pageSize }: TicketQuery): Observable<TicketPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (q) {
      params = params.set('q', q);
    }
    if (status) {
      params = params.set('status', status);
    }
    if (priority) {
      params = params.set('priority', priority);
    }

    return this.http.get<TicketPage>(this.api.tickets, { params });
  }

  detail(id: number): Observable<Ticket> {
    return this.http.get<Ticket>(this.ticketUrl(id));
  }

  create({ title, description, priority }: TicketWriteRequest): Observable<Ticket> {
    return this.http.post<Ticket>(this.api.tickets, { title, description, priority });
  }

  update(id: number, { title, description, priority }: TicketWriteRequest): Observable<Ticket> {
    return this.http.put<Ticket>(this.ticketUrl(id), { title, description, priority });
  }

  changeStatus(id: number, status: TicketStatus): Observable<Ticket> {
    return this.http.patch<Ticket>(`${this.ticketUrl(id)}/status`, { status });
  }

  listComments(id: number): Observable<readonly TicketComment[]> {
    return this.http.get<readonly TicketComment[]>(this.commentsUrl(id), { params: commentParams });
  }

  addComment(id: number, comment: string): Observable<TicketComment> {
    return this.http.post<TicketComment>(this.commentsUrl(id), { comment }, { params: commentParams });
  }

  capabilities(id: number): Observable<TicketCapabilities> {
    return this.http.get<TicketCapabilities>(this.supportUrl(id));
  }

  setSupport(id: number, assigned: boolean): Observable<TicketCapabilities> {
    const url = this.supportUrl(id);
    return assigned ? this.http.put<TicketCapabilities>(url, null) : this.http.delete<TicketCapabilities>(url);
  }

  private supportUrl(id: number): string {
    return `${this.ticketUrl(id)}/support`;
  }

  private commentsUrl(id: number): string {
    return `${this.ticketUrl(id)}/comments`;
  }

  private ticketUrl(id: number): string {
    return `${this.api.tickets}/${id}`;
  }
}
