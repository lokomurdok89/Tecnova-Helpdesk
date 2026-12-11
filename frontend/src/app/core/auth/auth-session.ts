import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Subject } from 'rxjs';
import { LoginResponse } from './login-response';
import { SessionUser } from './session-user';

@Injectable({ providedIn: 'root' })
export class AuthSession {
  private readonly router = inject(Router);
  private readonly active = signal<{ credentials: LoginResponse; user: SessionUser } | null>(null);
  private readonly sessionChanges = new Subject<void>();
  private expiryTimer: ReturnType<typeof setTimeout> | undefined;

  readonly isAuthenticated = computed(() => this.accessToken() !== null);
  readonly user = computed(() => this.active()?.user ?? null);
  readonly changed = this.sessionChanges.asObservable();

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.expiryTimer));
  }

  getAccessToken(): string | null {
    return this.accessToken();
  }

  hasValidSession(): boolean {
    if (this.accessToken() !== null) {
      return true;
    }

    if (this.active()) {
      this.clear();
    }
    return false;
  }

  establish(credentials: LoginResponse, user: SessionUser): void {
    clearTimeout(this.expiryTimer);
    this.active.set({ credentials, user });
    this.sessionChanges.next();
    this.scheduleExpiry(credentials);
  }

  logout(): void {
    this.clear();
    void this.router.navigateByUrl('/login', { replaceUrl: true });
  }

  rejectAuthorization(authorization: string | null): void {
    const current = this.active()?.credentials;
    if (current && authorization === `Bearer ${current.accessToken}`) {
      this.logout();
    }
  }

  private accessToken(): string | null {
    const current = this.active()?.credentials;
    return current && Date.parse(current.expiresAt) > Date.now() ? current.accessToken : null;
  }

  private clear(): void {
    clearTimeout(this.expiryTimer);
    this.active.set(null);
    this.sessionChanges.next();
  }

  private scheduleExpiry(credentials: LoginResponse): void {
    const remaining = Date.parse(credentials.expiresAt) - Date.now();
    if (!Number.isFinite(remaining) || remaining <= 0) {
      this.logout();
      return;
    }

    // Browsers cap a single timeout at the maximum signed 32-bit integer.
    const maximumTimeout = 2_147_483_647;
    this.expiryTimer = setTimeout(() => this.scheduleExpiry(credentials), Math.min(remaining, maximumTimeout));
  }
}
