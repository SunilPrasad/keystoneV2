import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { Designations } from './designations.models';

/** REQ-SETUP-008. Every change answers with the whole list, so the page just shows what comes back. */
@Injectable({ providedIn: 'root' })
export class DesignationsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<Designations> {
    return this.http.get<Designations>('/api/designations');
  }

  create(name: string): Observable<Designations> {
    return this.http.post<Designations>('/api/designations', { name });
  }

  rename(designationId: string, name: string): Observable<Designations> {
    return this.http.put<Designations>(`/api/designations/${designationId}`, { name });
  }

  remove(designationId: string): Observable<Designations> {
    return this.http.delete<Designations>(`/api/designations/${designationId}`);
  }
}
