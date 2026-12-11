import { Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  catchError, distinctUntilChanged, EMPTY, finalize, map, merge, of, pairwise,
  startWith, Subject, switchMap, takeUntil, tap, timer,
} from 'rxjs';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiFailure } from '../../../core/http/api-failure';
import { ContextToast } from '../../../shared/context-toast/context-toast';
import { Pagination } from '../../../shared/pagination/pagination';
import { TicketFilters } from '../models/ticket-filters';
import { TicketPage } from '../models/ticket-page';
import { TicketPriority, ticketPriorities } from '../models/ticket-priority';
import { TicketQuery } from '../models/ticket-query';
import { TicketStatus, ticketStatuses } from '../models/ticket-status';
import { priorityLabels, statusLabels } from '../ticket-labels';
import { TicketTable } from '../ticket-table/ticket-table';
import { TicketsService } from '../tickets-service';

const pageSize = 20;
const searchDelayMs = 300;

@Component({
  imports: [ContextToast, Pagination, ReactiveFormsModule, RouterLink, TicketTable],
  templateUrl: './ticket-list.html',
})
export class TicketList {
  private readonly tickets = inject(TicketsService);
  private readonly session = inject(AuthSession);
  private readonly requestedPages = new Subject<number>();
  private readonly resultsHeading = viewChild.required<ElementRef<HTMLHeadingElement>>('resultsHeading');
  private lastPageRequested = 1;

  protected readonly filters = new FormGroup({
    q: new FormControl('', { nonNullable: true }),
    status: new FormControl<TicketStatus | ''>('', { nonNullable: true }),
    priority: new FormControl<TicketPriority | ''>('', { nonNullable: true }),
  });
  protected readonly priorities = ticketPriorities;
  protected readonly statuses = ticketStatuses;
  protected readonly priorityLabels = priorityLabels;
  protected readonly statusLabels = statusLabels;
  protected readonly isSupport = computed(() => this.session.user()?.role === 'Support');

  protected readonly loading = signal(true);
  protected readonly error = signal<ApiFailure | null>(null);
  protected readonly result = signal<TicketPage | null>(null);
  protected readonly totalPages = computed(() => {
    const result = this.result();
    return result ? Math.ceil(result.total / result.pageSize) : 0;
  });

  constructor() {
    this.filters.valueChanges.pipe(
      map(() => this.criteria()),
      startWith(this.criteria()),
      distinctUntilChanged((previous, current) =>
        previous.q === current.q && previous.status === current.status && previous.priority === current.priority),
      startWith(null),
      pairwise(),
      switchMap(([previous, current]) => {
        if (!current) {
          return EMPTY;
        }

        this.beginLoading();
        const searchOnly = previous && previous.status === current.status && previous.priority === current.priority;
        const firstPage = searchOnly ? timer(searchDelayMs).pipe(map(() => 1)) : of(1);

        return merge(firstPage, this.requestedPages).pipe(
          switchMap(page => this.fetch({ ...current, page, pageSize })),
        );
      }),
      takeUntil(this.session.changed.pipe(tap(() => this.result.set(null)))),
      takeUntilDestroyed(),
    ).subscribe();
  }

  protected goToPage(page: number): void {
    const result = this.result();
    if (!this.loading() && result && page >= 1 && page <= this.totalPages() && page !== result.page) {
      this.resultsHeading().nativeElement.focus();
      this.requestedPages.next(page);
    }
  }

  protected retry(): void {
    if (!this.loading()) {
      this.requestedPages.next(this.lastPageRequested);
    }
  }

  protected resetFilters(): void {
    this.filters.reset();
  }

  private criteria(): TicketFilters {
    const filters = this.filters.getRawValue();
    return { ...filters, q: filters.q.trim() };
  }

  private beginLoading(): void {
    this.loading.set(true);
    this.error.set(null);
    this.result.set(null);
  }

  private fetch(query: TicketQuery) {
    this.lastPageRequested = query.page;
    this.beginLoading();
    return this.tickets.list(query).pipe(
      tap(result => this.result.set(result)),
      catchError((cause: unknown) => {
        this.error.set(ApiFailure.from(cause));
        return EMPTY;
      }),
      finalize(() => this.loading.set(false)),
    );
  }
}
