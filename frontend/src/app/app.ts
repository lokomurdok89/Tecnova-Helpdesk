import { afterNextRender, Component, computed, DOCUMENT, ElementRef, inject, Injector, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, NavigationStart, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthSession } from './core/auth/auth-session';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
})
export class App {
  private readonly session = inject(AuthSession);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly injector = inject(Injector);
  private readonly content = viewChild.required<ElementRef<HTMLElement>>('content');
  protected readonly isAuthenticated = this.session.isAuthenticated;
  protected readonly user = this.session.user;
  protected readonly isSupport = computed(() => this.user()?.role === 'Support');

  constructor() {
    let previousFocus: Element | null = null;
    this.router.events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationStart) {
        previousFocus = this.document.activeElement;
      } else if (event instanceof NavigationEnd) {
        const outgoingFocus = previousFocus;
        afterNextRender(() => this.focusAfterNavigation(event.id, outgoingFocus), { injector: this.injector });
      }
    });
  }

  protected logout(): void {
    this.session.logout();
  }

  protected skipToContent(event: MouseEvent): void {
    event.preventDefault();
    this.content().nativeElement.focus();
  }

  private focusAfterNavigation(navigationId: number, outgoingFocus: Element | null): void {
    if (this.router.lastSuccessfulNavigation()?.id !== navigationId || this.router.currentNavigation()) {
      return;
    }

    const content = this.content().nativeElement;
    const active = this.document.activeElement;
    if (active === this.document.body || (active === outgoingFocus && content.contains(active))) {
      content.focus();
    }
  }
}
