import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { ApiFailure } from '../../../core/http/api-failure';
import { ContextToast } from '../../../shared/context-toast/context-toast';
import { nonBlank } from '../../../shared/forms/non-blank';

const supportAlias = 'demo.support';

@Component({
  imports: [ContextToast, ReactiveFormsModule],
  templateUrl: './login.html',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [nonBlank, control => control.value === supportAlias ? null : Validators.email(control)],
    }),
    password: new FormControl('', { nonNullable: true, validators: nonBlank }),
  });
  protected readonly submitted = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<ApiFailure | null>(null);
  protected readonly showPassword = signal(false);

  protected togglePassword(): void {
    this.showPassword.update(visible => !visible);
  }

  protected submit(): void {
    if (this.saving()) {
      return;
    }

    this.submitted.set(true);
    this.error.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.auth.login(this.form.getRawValue()).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.saving.set(false)),
    ).subscribe({
      next: () => {
        this.form.reset();
        this.showPassword.set(false);
        void this.router.navigateByUrl('/dashboard', { replaceUrl: true });
      },
      error: (error: unknown) => this.error.set(ApiFailure.from(error)),
    });
  }
}
