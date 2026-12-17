import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Matches the API's PasswordResetResponse (REQ-SETUP-006). */
export interface PasswordReset {
  email: string;
  minimumPasswordLength: number;
}

/** Forgot password, all before sign-in. */
@Injectable({ providedIn: 'root' })
export class PasswordResetApi {
  private readonly http = inject(HttpClient);

  /** Fresh anti-forgery tokens first, as for sign-in. */
  antiforgery(): Observable<unknown> {
    return this.http.get('/api/auth/antiforgery');
  }

  /** Always answers with the same message, whether or not the email has an account (AC-1). */
  request(email: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>('/api/auth/forgot-password', { email });
  }

  open(token: string): Observable<PasswordReset> {
    return this.http.get<PasswordReset>(`/api/auth/reset-password/${encodeURIComponent(token)}`);
  }

  /** Sets the new password and signs the member in. */
  reset(token: string, password: string): Observable<void> {
    return this.http.post<void>(`/api/auth/reset-password/${encodeURIComponent(token)}`, {
      password,
    });
  }
}
