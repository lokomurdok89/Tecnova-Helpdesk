import { Component, input } from '@angular/core';

@Component({
  selector: 'app-context-toast',
  templateUrl: './context-toast.html',
})
export class ContextToast {
  readonly message = input<string | null>(null);
  readonly description = input<string | null>(null);
  readonly politeness = input<'polite' | 'assertive'>('assertive');
}
