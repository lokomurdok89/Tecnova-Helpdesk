import { Component, input, output } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ApiFailure } from '../../../../core/http/api-failure';

@Component({
  selector: 'app-comment-form',
  imports: [ReactiveFormsModule],
  templateUrl: './comment-form.html',
})
export class CommentForm {
  readonly form = input.required<FormGroup<{ comment: FormControl<string> }>>();
  readonly disabled = input.required<boolean>();
  readonly saving = input.required<boolean>();
  readonly error = input.required<ApiFailure | null>();
  readonly message = input.required<string | null>();
  readonly publish = output<void>();
}
