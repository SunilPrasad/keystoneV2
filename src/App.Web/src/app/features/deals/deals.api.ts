import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { DealRequest, Deals } from './deals.models';

/** REQ-DEAL-001. Every change answers with the page for the deal's team and month. */
@Injectable({ providedIn: 'root' })
export class DealsApi {
  private readonly http = inject(HttpClient);

  get(teamId: string | null, month: string | null): Observable<Deals> {
    let params = new HttpParams();
    if (teamId) params = params.set('teamId', teamId);
    if (month) params = params.set('month', month);
    return this.http.get<Deals>('/api/deals', { params });
  }

  log(deal: DealRequest): Observable<Deals> {
    return this.http.post<Deals>('/api/deals', deal);
  }

  change(dealId: string, deal: DealRequest): Observable<Deals> {
    return this.http.put<Deals>(`/api/deals/${dealId}`, deal);
  }

  remove(dealId: string): Observable<Deals> {
    return this.http.delete<Deals>(`/api/deals/${dealId}`);
  }
}
