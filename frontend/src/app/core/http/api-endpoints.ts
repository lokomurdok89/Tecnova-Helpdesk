import { DOCUMENT, inject, Injectable } from '@angular/core';
import { API_BASE_URL } from './api-base-url';

@Injectable({ providedIn: 'root' })
export class ApiEndpoints {
  private readonly document = inject(DOCUMENT);
  private readonly root = new URL(inject(API_BASE_URL), this.document.baseURI);
  private readonly rootPath = this.root.pathname.replace(/\/+$/, '');

  readonly login = this.endpoint('/auth/login');
  readonly session = this.endpoint('/session');
  readonly dashboard = this.endpoint('/dashboard');
  readonly tickets = this.endpoint('/tickets');

  contains(url: string): boolean {
    const request = URL.parse(url, this.document.baseURI);
    if (!request || request.origin !== this.root.origin || request.username || request.password) {
      return false;
    }

    return request.pathname === this.rootPath || request.pathname.startsWith(`${this.rootPath}/`);
  }

  isLogin(url: string): boolean {
    const request = URL.parse(url, this.document.baseURI);
    return request !== null && request.origin === this.root.origin &&
      request.pathname.replace(/\/+$/, '') === `${this.rootPath}/auth/login`;
  }

  private endpoint(path: string): string {
    return `${this.root.origin}${this.rootPath}${path}`;
  }
}
