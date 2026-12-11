import { Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, EMPTY, finalize, startWith, Subject, switchMap, takeUntil, tap } from 'rxjs';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiFailure } from '../../../core/http/api-failure';
import { focusOnReplacement } from '../../../shared/a11y/focus-on-replacement';
import { ContextToast } from '../../../shared/context-toast/context-toast';
import { MetricCard } from '../../../shared/metric-card/metric-card';
import { ticketPriorities } from '../../tickets/models/ticket-priority';
import { ticketStatuses } from '../../tickets/models/ticket-status';
import { priorityLabels, statusLabels } from '../../tickets/ticket-labels';
import { TicketTable } from '../../tickets/ticket-table/ticket-table';
import { DashboardService } from '../dashboard-service';
import { DashboardSummary } from '../models/dashboard-summary';

@Component({
  imports: [ContextToast, MetricCard, RouterLink, TicketTable],
  templateUrl: './dashboard-page.html',
})
export class DashboardPage {
  private readonly dashboard = inject(DashboardService);
  private readonly session = inject(AuthSession);
  private readonly reload = new Subject<void>();
  private readonly heading = viewChild<ElementRef<HTMLHeadingElement>>('dashboardHeading');
  private readonly retryButton = viewChild<ElementRef<HTMLButtonElement>>('dashboardRetry');

  protected readonly summary = signal<DashboardSummary | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<ApiFailure | null>(null);
  protected readonly isSupport = computed(() => this.session.user()?.role === 'Support');
  protected readonly priorities = ticketPriorities;
  protected readonly statuses = ticketStatuses;
  protected readonly priorityLabels = priorityLabels;
  protected readonly statusLabels = statusLabels;

  constructor() {
    this.reload.pipe(
      startWith(undefined),
      switchMap(() => this.fetch()),
      takeUntil(this.session.changed.pipe(tap(() => this.summary.set(null)))),
      takeUntilDestroyed(),
    ).subscribe();
  }

  protected retry(): void {
    if (!this.loading()) {
      focusOnReplacement(this.retryButton()?.nativeElement, this.heading()?.nativeElement, undefined);
      this.reload.next();
    }
  }

  private fetch() {
    this.loading.set(true);
    this.error.set(null);
    return this.dashboard.summary().pipe(
      tap(summary => this.summary.set(summary)),
      catchError((cause: unknown) => {
        this.error.set(ApiFailure.from(cause));
        return EMPTY;
      }),
      finalize(() => this.loading.set(false)),
    );
  }
}
