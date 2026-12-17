import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { RoleRequest, Roles } from './roles.models';

/** REQ-SETUP-004. Every change answers with the whole Roles screen, so the page just shows what comes back. */
@Injectable({ providedIn: 'root' })
export class RolesApi {
  private readonly http = inject(HttpClient);

  list(): Observable<Roles> {
    return this.http.get<Roles>('/api/roles');
  }

  create(role: RoleRequest): Observable<Roles> {
    return this.http.post<Roles>('/api/roles', role);
  }

  change(roleId: string, role: RoleRequest): Observable<Roles> {
    return this.http.put<Roles>(`/api/roles/${roleId}`, role);
  }

  remove(roleId: string): Observable<Roles> {
    return this.http.delete<Roles>(`/api/roles/${roleId}`);
  }

  give(roleId: string, memberId: string): Observable<Roles> {
    return this.http.put<Roles>(`/api/roles/${roleId}/people/${memberId}`, {});
  }

  take(roleId: string, memberId: string): Observable<Roles> {
    return this.http.delete<Roles>(`/api/roles/${roleId}/people/${memberId}`);
  }
}
