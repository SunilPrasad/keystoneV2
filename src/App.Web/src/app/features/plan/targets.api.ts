import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { Targets } from './targets.models';

/** REQ-PLAN-001. Every change answers with the screen for that team and month. */
@Injectable({ providedIn: 'root' })
export class TargetsApi {
  private readonly http = inject(HttpClient);

  get(teamId: string | null, month: string | null): Observable<Targets> {
    let params = new HttpParams();
    if (teamId) params = params.set('teamId', teamId);
    if (month) params = params.set('month', month);
    return this.http.get<Targets>('/api/targets', { params });
  }

  /** A null amount clears the override. */
  setPodOverride(podId: string, month: string, amount: number | null): Observable<Targets> {
    return this.http.put<Targets>(`/api/targets/pods/${podId}/override`, { month, amount });
  }

  setTeamOverride(teamId: string, month: string, amount: number | null): Observable<Targets> {
    return this.http.put<Targets>(`/api/targets/teams/${teamId}/override`, { month, amount });
  }

  changeSettings(
    teamId: string,
    fromMonth: string,
    targetMultiple: number,
    buildingFrom: number,
    excellentFrom: number,
  ): Observable<Targets> {
    return this.http.put<Targets>(`/api/targets/teams/${teamId}/settings`, {
      fromMonth,
      targetMultiple,
      buildingFrom,
      excellentFrom,
    });
  }
}
