import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiEndpoints } from '../../core/http/api-endpoints';
import { DashboardSummary } from './models/dashboard-summary';

@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiEndpoints);

  summary(): Observable<DashboardSummary> {
    return this.http.get<DashboardSummary>(this.api.dashboard);
  }
}
