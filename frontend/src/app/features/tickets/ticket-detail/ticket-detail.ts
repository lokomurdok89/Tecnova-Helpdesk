import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, EMPTY, finalize, forkJoin, map, startWith, Subject, switchMap, takeUntil, tap } from 'rxjs';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiFailure } from '../../../core/http/api-failure';
import { ambiguousSupportTitle } from '../../../core/http/api-messages';
import { focusOnReplacement } from '../../../shared/a11y/focus-on-replacement';
import { ContextToast } from '../../../shared/context-toast/context-toast';
import { Ticket } from '../models/ticket';
import { TicketCapabilities } from '../models/ticket-capabilities';
import { TicketStatus } from '../models/ticket-status';
import { parseTicketId } from '../ticket-id';
import { priorityLabels, statusLabels } from '../ticket-labels';
import { ticketMessages, ticketWriteNavigation } from '../ticket-messages';
import { TicketsService } from '../tickets-service';
import { availableTicketStatuses } from './available-ticket-statuses';
import { CommentForm } from './comment-form/comment-form';
import { CommentThread } from './comment-thread/comment-thread';
import { TicketConversation } from './ticket-conversation';

@Component({
  imports: [DatePipe, ReactiveFormsModule, RouterLink, CommentForm, CommentThread, ContextToast],
  providers: [TicketConversation],
  templateUrl: './ticket-detail.html',
})
export class TicketDetail {
  private readonly tickets = inject(TicketsService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly conversation = inject(TicketConversation);
  private readonly session = inject(AuthSession);
  private readonly reload = new Subject<void>();
  private readonly accessInvalidated = new Subject<void>();
  private readonly navigationInfo = inject(Router).currentNavigation()?.extras.info;
  private readonly initialId = parseTicketId(this.route.snapshot.paramMap.get('id'));
  private readonly workspace = viewChild<ElementRef<HTMLDivElement>>('detailWorkspace');
  private readonly backLink = viewChild<ElementRef<HTMLAnchorElement>>('detailBackLink');
  private readonly statusHeading = viewChild<ElementRef<HTMLHeadingElement>>('statusHeading');
  private readonly statusFormElement = viewChild<ElementRef<HTMLFormElement>>('statusFormElement');

  protected readonly priorityLabels = priorityLabels;
  protected readonly statusLabels = statusLabels;
  protected readonly ticket = signal<Ticket | null>(null);
  protected readonly user = this.session.user;
  protected readonly loading = signal(true);
  protected readonly error = signal<ApiFailure | null>(null);
  protected readonly notFoundHint = ticketMessages.notFoundHint;
  protected readonly capabilities = signal<TicketCapabilities | null>(null);
  protected readonly savingSupport = signal(false);
  protected readonly refreshBlocked = computed(() => this.loading() || this.savingSupport());
  protected readonly supportError = signal<ApiFailure | null>(null);
  protected readonly supportMessage = signal<string | null>(null);
  protected readonly statusForm = new FormGroup({
    status: new FormControl<TicketStatus | ''>('', { nonNullable: true, validators: Validators.required }),
  });
  protected readonly statusOptions = computed(() => {
    const current = this.ticket();
    return current && this.capabilities()?.canChangeStatus ? availableTicketStatuses(current.status) : [];
  });
  protected readonly changingStatus = signal(false);
  protected readonly statusError = signal<ApiFailure | null>(null);
  protected readonly statusMessage = signal<string | null>(null);
  protected readonly comments = this.conversation.comments;
  protected readonly commentsLoading = this.conversation.loading;
  protected readonly commentsError = this.conversation.loadError;
  protected readonly commentForm = this.conversation.form;
  protected readonly savingComment = this.conversation.saving;
  protected readonly commentError = this.conversation.error;
  protected readonly commentMessage = this.conversation.message;
  protected readonly writeMessage = computed(() => {
    if (this.ticket()?.id !== this.initialId) {
      return null;
    }
    if (this.navigationInfo === ticketWriteNavigation.created) {
      return ticketMessages.created;
    }
    return this.navigationInfo === ticketWriteNavigation.updated ? ticketMessages.updated : null;
  });

  constructor() {
    this.conversation.unavailable.pipe(takeUntilDestroyed()).subscribe(failure => this.showUnavailable(failure));

    this.route.paramMap.pipe(
      map(params => parseTicketId(params.get('id'))),
      distinctUntilChanged(),
      tap(() => this.clearTicket()),
      switchMap(id => this.reload.pipe(startWith(undefined), switchMap(() => this.fetch(id)))),
      takeUntil(this.session.changed.pipe(tap(() => this.clearTicket()))),
      takeUntilDestroyed(),
    ).subscribe();
  }

  protected retry(): void {
    if (!this.refreshBlocked()) {
      this.reload.next();
    }
  }

  protected retryComments(): void {
    this.conversation.retry();
  }

  protected submitComment(): void {
    const ticket = this.ticket();
    if (ticket && this.capabilities()?.canComment) {
      this.conversation.submit(ticket.id);
    }
  }

  protected setSupport(assigned: boolean): void {
    const ticket = this.ticket();
    const capabilities = this.capabilities();
    if (this.refreshBlocked() || !ticket || !capabilities?.canManageSupport || capabilities.assigned === assigned) {
      return;
    }

    this.supportError.set(null);
    this.supportMessage.set(null);
    this.savingSupport.set(true);
    this.tickets.setSupport(ticket.id, assigned).pipe(
      takeUntil(this.accessInvalidated),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.savingSupport.set(false)),
    ).subscribe({
      next: result => {
        this.capabilities.set(result);
        this.supportMessage.set(result.assigned ? ticketMessages.supportAssigned : ticketMessages.supportWithdrawn);
      },
      error: (cause: unknown) => {
        const failure = ApiFailure.from(cause);
        if (failure.status === 404) {
          this.showUnavailable(failure);
        } else {
          this.supportError.set(assigned && failure.status === 409 && failure.message !== ambiguousSupportTitle
            ? new ApiFailure(409, ticketMessages.supportUnavailable, failure.traceId)
            : failure);
        }
      },
    });
  }

  protected submitStatus(): void {
    const ticket = this.ticket();
    const { status } = this.statusForm.getRawValue();
    if (!ticket || !status || !this.statusOptions().includes(status) || this.changingStatus()) {
      return;
    }

    this.statusError.set(null);
    this.statusMessage.set(null);
    const form = this.statusFormElement()?.nativeElement;
    const outgoingFocus = form?.ownerDocument.activeElement;
    this.changingStatus.set(true);
    this.tickets.changeStatus(ticket.id, status).pipe(
      takeUntil(this.accessInvalidated),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.changingStatus.set(false)),
    ).subscribe({
      next: updated => {
        if (updated.status === 'Closed') {
          focusOnReplacement(form, this.statusHeading()?.nativeElement, outgoingFocus);
        }
        this.ticket.set(updated);
        this.statusForm.reset();
        this.statusMessage.set(ticketMessages.statusUpdated);
      },
      error: (cause: unknown) => {
        const failure = ApiFailure.from(cause);
        if (failure.status === 404) {
          this.showUnavailable(failure);
        } else {
          this.statusError.set(failure);
        }
      },
    });
  }

  private fetch(id: number | null) {
    this.ticket.set(null);
    this.capabilities.set(null);
    this.statusForm.reset();
    this.statusError.set(null);
    this.statusMessage.set(null);
    if (id === null) {
      this.loading.set(false);
      this.error.set(new ApiFailure(404));
      return EMPTY;
    }

    this.loading.set(true);
    this.error.set(null);
    return forkJoin({ ticket: this.tickets.detail(id), capabilities: this.tickets.capabilities(id) }).pipe(
      takeUntil(this.accessInvalidated),
      tap(({ ticket, capabilities }) => {
        this.ticket.set(ticket);
        this.capabilities.set(capabilities);
        this.conversation.open(ticket.id);
      }),
      catchError((cause: unknown) => {
        const failure = ApiFailure.from(cause);
        if (failure.status === 404 || failure.status === 403) {
          this.showUnavailable(failure);
        } else {
          this.error.set(failure);
        }
        return EMPTY;
      }),
      finalize(() => this.loading.set(false)),
    );
  }

  private showUnavailable(failure: ApiFailure): void {
    const link = this.backLink()?.nativeElement;
    if (link && link.ownerDocument.activeElement !== link) {
      focusOnReplacement(this.workspace()?.nativeElement, link, undefined);
    }
    this.clearTicket();
    this.error.set(failure);
  }

  private clearTicket(): void {
    this.accessInvalidated.next();
    this.ticket.set(null);
    this.capabilities.set(null);
    this.supportError.set(null);
    this.supportMessage.set(null);
    this.conversation.clear();
  }
}
