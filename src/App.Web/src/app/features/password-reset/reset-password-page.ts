import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideLoaderCircle } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { Session } from '../../core/session';
import { AuthLayout } from '../../shared/ui/auth-layout';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { PasswordField } from '../../shared/ui/password-field';
import { PasswordReset, PasswordResetApi } from './password-reset.api';

/**
 * REQ-SETUP-006 AC-3 and AC-5: opened from the reset email. The member chooses a new password and is signed in;
 * every other session ends (REQ-SETUP-007).
 */
@Component({
  selector: 'app-reset-password-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    HlmButtonImports,
    AuthLayout,
    ErrorAlert,
    PasswordField,
  ],
  providers: [provideIcons({ lucideLoaderCircle })],
  template: `
    <app-auth-layout>
      @if (loadError(); as message) {
        <div class="flex flex-col gap-4">
          <h1 class="text-3xl font-bold tracking-tight">Link not valid</h1>
          <app-error-alert [message]="message" />
          <a
            routerLink="/forgot-password"
            class="text-sm font-semibold text-primary hover:underline"
            >Ask for a new link</a
          >
        </div>
      } @else if (reset(); as reset) {
        <div class="flex flex-col gap-2">
          <h1 class="text-3xl font-bold tracking-tight">Choose a new password</h1>
          <p class="text-body break-all text-text-muted">For {{ reset.email }}</p>
        </div>
        <form class="flex flex-col gap-5" novalidate (submit)="$event.preventDefault(); save()">
          <app-error-alert [message]="error()" />
          <app-password-field
            [control]="password"
            inputId="reset-password"
            label="New password"
            [hint]="hint()"
          />
          <button hlmBtn type="submit" class="h-12 w-full text-body" [disabled]="busy()">
            @if (busy()) {
              <ng-icon
                name="lucideLoaderCircle"
                class="animate-spin"
                size="18"
                aria-hidden="true"
              />
            }
            Save and sign in
          </button>
        </form>
      } @else {
        <p class="text-body text-text-muted">Opening your link…</p>
      }
    </app-auth-layout>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResetPasswordPage implements OnInit {
  private readonly api = inject(PasswordResetApi);
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  /** From the route: /reset-password/:token. */
  readonly token = input.required<string>();

  protected readonly reset = signal<PasswordReset | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly password = new FormControl('', { nonNullable: true });
  protected readonly hint = computed(
    () =>
      `At least ${this.reset()?.minimumPasswordLength ?? 10} characters. You'll be signed out on your other devices.`,
  );

  async ngOnInit(): Promise<void> {
    try {
      this.reset.set(await firstValueFrom(this.api.open(this.token())));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  protected async save(): Promise<void> {
    const reset = this.reset();
    if (reset === null) {
      return;
    }

    if (this.password.value.length < reset.minimumPasswordLength) {
      this.error.set(`Choose a password of at least ${reset.minimumPasswordLength} characters.`);
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.api.antiforgery());
      await firstValueFrom(this.api.reset(this.token(), this.password.value));
      await this.session.load();
      await this.router.navigate(['/']);
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
