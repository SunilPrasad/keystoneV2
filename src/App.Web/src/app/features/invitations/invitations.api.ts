import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Matches the API's InvitationResponse (REQ-SETUP-005). The email can't be changed. */
export interface Invitation {
  name: string;
  email: string;
  companyName: string;
  minimumPasswordLength: number;
}

/** The accept page's calls, made before anyone is signed in. */
@Injectable({ providedIn: 'root' })
export class InvitationsApi {
  private readonly http = inject(HttpClient);

  open(token: string): Observable<Invitation> {
    return this.http.get<Invitation>(`/api/invitations/${encodeURIComponent(token)}`);
  }

  /** Fresh anti-forgery tokens first, as for sign-in. Accepting signs the person in. */
  antiforgery(): Observable<unknown> {
    return this.http.get('/api/auth/antiforgery');
  }

  accept(token: string, password: string): Observable<void> {
    return this.http.post<void>(`/api/invitations/${encodeURIComponent(token)}/accept`, {
      password,
    });
  }
}
