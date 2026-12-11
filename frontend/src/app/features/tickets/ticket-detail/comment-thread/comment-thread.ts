import { DatePipe } from '@angular/common';
import { Component, ElementRef, input, output, viewChild } from '@angular/core';
import { ApiFailure } from '../../../../core/http/api-failure';
import { focusOnReplacement } from '../../../../shared/a11y/focus-on-replacement';
import { TicketComment } from '../../models/ticket-comment';

@Component({
  selector: 'app-comment-thread',
  imports: [DatePipe],
  templateUrl: './comment-thread.html',
})
export class CommentThread {
  private readonly heading = viewChild<ElementRef<HTMLHeadingElement>>('commentsHeading');
  private readonly retryButton = viewChild<ElementRef<HTMLButtonElement>>('retryCommentsButton');

  readonly comments = input.required<readonly TicketComment[]>();
  readonly loading = input.required<boolean>();
  readonly error = input.required<ApiFailure | null>();
  readonly viewerId = input.required<string | null>();
  readonly retry = output<void>();

  protected requestRetry(): void {
    focusOnReplacement(this.retryButton()?.nativeElement, this.heading()?.nativeElement, undefined);
    this.retry.emit();
  }
}
