import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { CompanySettings, CompanySummary, UpdateCompanySettings } from './company.models';

@Injectable({ providedIn: 'root' })
export class CompanyApi {
  private readonly http = inject(HttpClient);

  summary(): Observable<CompanySummary> {
    return this.http.get<CompanySummary>('/api/company/summary');
  }

  settings(): Observable<CompanySettings> {
    return this.http.get<CompanySettings>('/api/company/settings');
  }

  save(settings: UpdateCompanySettings): Observable<CompanySettings> {
    return this.http.put<CompanySettings>('/api/company/settings', settings);
  }
}
