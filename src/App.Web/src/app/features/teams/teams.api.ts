import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { Teams, TeamWeeklyOffRequest } from './teams.models';

/** REQ-SETUP-002. Every change answers with the whole Teams screen, so the page just shows what comes back. */
@Injectable({ providedIn: 'root' })
export class TeamsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<Teams> {
    return this.http.get<Teams>('/api/teams');
  }

  addTeam(name: string): Observable<Teams> {
    return this.http.post<Teams>('/api/teams', { name });
  }

  renameTeam(teamId: string, name: string): Observable<Teams> {
    return this.http.put<Teams>(`/api/teams/${teamId}`, { name });
  }

  changeWeeklyOff(teamId: string, change: TeamWeeklyOffRequest): Observable<Teams> {
    return this.http.put<Teams>(`/api/teams/${teamId}/weekly-off`, change);
  }

  removeTeam(teamId: string): Observable<Teams> {
    return this.http.delete<Teams>(`/api/teams/${teamId}`);
  }

  addPod(teamId: string, name: string): Observable<Teams> {
    return this.http.post<Teams>(`/api/teams/${teamId}/pods`, { name });
  }

  renamePod(teamId: string, podId: string, name: string): Observable<Teams> {
    return this.http.put<Teams>(`/api/teams/${teamId}/pods/${podId}`, { name });
  }

  removePod(teamId: string, podId: string): Observable<Teams> {
    return this.http.delete<Teams>(`/api/teams/${teamId}/pods/${podId}`);
  }
}
