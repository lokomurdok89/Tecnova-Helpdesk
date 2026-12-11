import { InjectionToken } from '@angular/core';

export const API_BASE_URL = new InjectionToken<string>('Helpdesk API base URL', {
  providedIn: 'root',
  factory: () => '/api',
});
