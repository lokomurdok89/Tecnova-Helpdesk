import { Component, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, EMPTY, finalize, map, skip, startWith, Subject, switchMap, takeUntil, tap } from 'rxjs';
import { AuthSession } from '../../../core/auth/auth-session';
import { ApiFailure } from '../../../core/http/api-failure';
import { focusOnReplacement } from '../../../shared/a11y/focus-on-replacement';
import { ContextToast } from '../../../shared/context-toast/context-toast';
import { nonBlank } from '../../../shared/forms/non-blank';
import { TicketPriority, ticketPriorities } from '../models/ticket-priority';
import { parseTicketId } from '../ticket-id';
import { priorityLabels } from '../ticket-labels';
import { ticketMessages, ticketWriteNavigation } from '../ticket-messages';
import { TicketsService } from '../tickets-service';

const titleLength = { minimum: 5, maximum: 120 };
const descriptionLength = { minimum: 10, maximum: 2000 };

@Component({
  imports: [ContextToast, ReactiveFormsModule, RouterLink],
  templateUrl: './ticket-form.html',
})
export class TicketForm {
  private readonly tickets = inject(TicketsService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly session = inject(AuthSession);
  private readonly reload = new Subject<void>();
  private readonly formElement = viewChild<ElementRef<HTMLFormElement>>('formElement');
  private readonly savedNotice = viewChild<ElementRef<HTMLElement>>('savedNotice');
  private readonly backLink = viewChild<ElementRef<HTMLAnchorElement>>('backLink');

  protected readonly priorities = ticketPriorities;
  protected readonly priorityLabels = priorityLabels;
  protected readonly editing = signal(this.route.snapshot.data['editing'] === true).asReadonly();
  protected readonly ticketId = signal<number | null>(null);
  protected readonly loading = signal(this.editing());
  protected readonly loadError = signal<ApiFailure | null>(null);
  protected readonly notFoundHint = ticketMessages.notFoundHint;
  protected readonly saving = signal(false);
  protected readonly savedTicketId = signal<number | null>(null);
  protected readonly submitted = signal(false);
  protected readonly error = signal<ApiFailure | null>(null);
  protected readonly form = new FormGroup({
    title: new FormControl('', {
      nonNullable: true,
      validators: [nonBlank, Validators.minLength(titleLength.minimum), Validators.maxLength(titleLength.maximum)],
    }),
    description: new FormControl('', {
      nonNullable: true,
      validators: [nonBlank, Validators.minLength(descriptionLength.minimum), Validators.maxLength(descriptionLength.maximum)],
    }),
    priority: new FormControl<TicketPriority | ''>('', { nonNullable: true, validators: Validators.required }),
  });

  constructor() {
    this.session.changed.pipe(takeUntilDestroyed()).subscribe(() => {
      this.form.disable({ emitEvent: false });
      this.form.reset();
      this.savedTicketId.set(null);
      this.ticketId.set(null);
      this.submitted.set(false);
      this.error.set(null);
      this.loadError.set(null);
    });

    if (this.editing()) {
      this.route.paramMap.pipe(
        map(params => parseTicketId(params.get('id'))),
        distinctUntilChanged(),
        switchMap(id => this.reload.pipe(startWith(undefined), switchMap(() => this.fetch(id)))),
        takeUntil(this.session.changed),
        takeUntilDestroyed(),
      ).subscribe();
    }
  }

  protected retry(): void {
    this.reload.next();
  }

  protected submit(): void {
    if (this.session.user()?.role !== 'Requester' || this.form.disabled ||
        this.saving() || this.savedTicketId() !== null || this.loading() || this.loadError()) {
      return;
    }

    this.submitted.set(true);
    this.error.set(null);
    const { title, description, priority } = this.form.getRawValue();
    if (this.form.invalid || !priority || !this.priorities.includes(priority)) {
      this.form.markAllAsTouched();
      return;
    }

    const form = this.formElement()?.nativeElement;
    const outgoingFocus = form?.ownerDocument.activeElement;
    this.saving.set(true);
    this.form.disable({ emitEvent: false });
    const request = { title, description, priority };
    const id = this.ticketId();
    const save = id === null ? this.tickets.create(request) : this.tickets.update(id, request);
    save.pipe(
      takeUntil(this.route.paramMap.pipe(skip(1))),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.saving.set(false)),
    ).subscribe({
      next: ticket => {
        this.savedTicketId.set(ticket.id);
        focusOnReplacement(form, this.savedNotice()?.nativeElement, outgoingFocus);
        // The saved-ticket link is still available if navigation fails or is cancelled.
        void this.router.navigate(['/tickets', ticket.id], {
          info: id === null ? ticketWriteNavigation.created : ticketWriteNavigation.updated,
        }).catch(() => undefined);
      },
      error: (cause: unknown) => {
        this.form.enable({ emitEvent: false });
        const failure = ApiFailure.from(cause);
        if (failure.status === 404 && id !== null) {
          focusOnReplacement(form, this.backLink()?.nativeElement, outgoingFocus);
          this.loadError.set(failure);
        } else {
          this.error.set(failure);
        }
      },
    });
  }

  private fetch(id: number | null) {
    this.ticketId.set(id);
    this.savedTicketId.set(null);
    this.form.enable({ emitEvent: false });
    this.form.reset();
    this.submitted.set(false);
    this.error.set(null);
    if (id === null) {
      this.loading.set(false);
      this.loadError.set(new ApiFailure(404));
      return EMPTY;
    }

    this.loading.set(true);
    this.loadError.set(null);
    return this.tickets.detail(id).pipe(
      tap(({ title, description, priority }) => this.form.reset({ title, description, priority })),
      catchError((cause: unknown) => {
        this.loadError.set(ApiFailure.from(cause));
        return EMPTY;
      }),
      finalize(() => this.loading.set(false)),
    );
  }
}
