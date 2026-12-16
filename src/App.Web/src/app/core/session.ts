import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export type PermissionScope = 'Own' | 'Pod' | 'Team' | 'Company';

/** Matches the API's MeResponse. */
export interface Me {
  memberId: string;
  name: string;
  email: string | null;
  permissions: Record<string, PermissionScope>;
}

/**
 * The signed-in member (REQ-PLAT-003). Permissions are used only to hide what the member can't use; the API checks
 * every call regardless.
 */
@Injectable({ providedIn: 'root' })
export class Session {
  private readonly http = inject(HttpClient);
  private readonly current = signal<Me | null>(null);

  readonly me = this.current.asReadonly();
  readonly signedIn = computed(() => this.current() !== null);

  can(permission: string): boolean {
    return this.current()?.permissions[permission] !== undefined;
  }

  /** Loads the member behind the session cookie; false when there is no valid session. */
  async load(): Promise<boolean> {
    try {
      this.current.set(await firstValueFrom(this.http.get<Me>('/api/auth/me')));
      return true;
    } catch {
      this.current.set(null);
      return false;
    }
  }

  async signIn(email: string, password: string): Promise<void> {
    // Fresh anti-forgery tokens first: ones from an ended session belong to the old user and are refused.
    await firstValueFrom(this.http.get('/api/auth/antiforgery'));
    await firstValueFrom(this.http.post('/api/auth/sign-in', { email, password }));
    await this.load();
  }

  async signOut(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/auth/sign-out', {}));
    } finally {
      this.clear();
    }
  }

  clear(): void {
    this.current.set(null);
  }
}
