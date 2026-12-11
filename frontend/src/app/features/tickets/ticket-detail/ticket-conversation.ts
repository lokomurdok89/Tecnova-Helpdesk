import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { catchError, distinctUntilChanged, EMPTY, filter, finalize, startWith, Subject, switchMap, takeUntil, tap } from 'rxjs';
import { ApiFailure } from '../../../core/http/api-failure';
import { nonBlank } from '../../../shared/forms/non-blank';
import { TicketComment } from '../models/ticket-comment';
import { ticketMessages } from '../ticket-messages';
import { TicketsService } from '../tickets-service';

const commentLength = { minimum: 2, maximum: 1000 };

@Injectable()
export class TicketConversation {
  private readonly tickets = inject(TicketsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly ticket = new Subject<number | null>();
  private readonly reload = new Subject<void>();
  private readonly accessLost = new Subject<ApiFailure>();

  readonly comments = signal<readonly TicketComment[]>([]);
  readonly loading = signal(false);
  readonly loadError = signal<ApiFailure | null>(null);
  readonly saving = signal(false);
  readonly error = signal<ApiFailure | null>(null);
  readonly message = signal<string | null>(null);
  readonly unavailable = this.accessLost.asObservable();
  readonly form = new FormGroup({
    comment: new FormControl('', {
      nonNullable: true,
      validators: [nonBlank, Validators.minLength(commentLength.minimum), Validators.maxLength(commentLength.maximum)],
    }),
  });

  constructor() {
    this.ticket.pipe(
      distinctUntilChanged(),
      switchMap(id => id === null ? EMPTY :
        this.reload.pipe(startWith(undefined), switchMap(() => this.fetch(id)))),
      takeUntilDestroyed(),
    ).subscribe();
  }

  open(id: number): void {
    this.ticket.next(id);
  }

  retry(): void {
    if (this.loadError() && !this.loading()) {
      this.reload.next();
    }
  }

  submit(id: number): void {
    if (this.saving() || this.loading() || this.loadError()) {
      return;
    }

    this.error.set(null);
    this.message.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.tickets.addComment(id, this.form.controls.comment.value).pipe(
      takeUntil(this.ticket.pipe(filter(current => current !== id))),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.saving.set(false)),
    ).subscribe({
      next: created => {
        this.comments.update(comments => [...comments, created]);
        this.form.reset();
        this.message.set(ticketMessages.commentAdded);
      },
      error: (cause: unknown) => this.reportFailure(cause, this.error.set),
    });
  }

  clear(): void {
    this.ticket.next(null);
    this.comments.set([]);
    this.loadError.set(null);
    this.error.set(null);
    this.message.set(null);
    this.form.reset();
  }

  private fetch(id: number) {
    this.loading.set(true);
    this.loadError.set(null);
    return this.tickets.listComments(id).pipe(
      tap(comments => this.comments.set(comments)),
      catchError((cause: unknown) => {
        this.reportFailure(cause, this.loadError.set);
        return EMPTY;
      }),
      finalize(() => this.loading.set(false)),
    );
  }

  private reportFailure(cause: unknown, setError: (failure: ApiFailure) => void): void {
    const failure = ApiFailure.from(cause);
    if (failure.status === 404) {
      this.accessLost.next(failure);
    } else {
      setError(failure);
    }
  }
}
