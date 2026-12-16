import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { Home } from './home.models';

/** REQ-HOME-001. Reads only. */
@Injectable({ providedIn: 'root' })
export class HomeApi {
  private readonly http = inject(HttpClient);

  get(teamId: string | null, month: string | null): Observable<Home> {
    let params = new HttpParams();
    if (teamId) params = params.set('teamId', teamId);
    if (month) params = params.set('month', month);
    return this.http.get<Home>('/api/home', { params });
  }
}
