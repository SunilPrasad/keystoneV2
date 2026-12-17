import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideLoaderCircle } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { AuthLayout } from '../../shared/ui/auth-layout';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { SuccessAlert } from '../../shared/ui/success-alert';
import { PasswordResetApi } from './password-reset.api';

/** REQ-SETUP-006 AC-1: ask for a reset link. The answer is the same whether or not the email has an account. */
@Component({
  selector: 'app-forgot-password-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    AuthLayout,
    ErrorAlert,
    SuccessAlert,
  ],
  providers: [provideIcons({ lucideLoaderCircle })],
  template: `
    <app-auth-layout>
      <div class="flex flex-col gap-2">
        <h1 class="text-3xl font-bold tracking-tight">Forgot your password?</h1>
        <p class="text-body text-text-muted">
          Enter the email you sign in with. We'll send you a link to choose a new password.
        </p>
      </div>

      <form class="flex flex-col gap-5" novalidate (submit)="$event.preventDefault(); send()">
        <app-error-alert [message]="error()" />
        <app-success-alert [message]="sent()" />
        <div class="flex flex-col gap-1.5">
          <label hlmLabel for="forgot-email" class="text-text-secondary">Email</label>
          <input
            hlmInput
            id="forgot-email"
            type="email"
            [formControl]="email"
            autocomplete="username"
            class="h-12 text-body"
          />
        </div>
        <button hlmBtn type="submit" class="h-12 w-full text-body" [disabled]="busy()">
          @if (busy()) {
            <ng-icon name="lucideLoaderCircle" class="animate-spin" size="18" aria-hidden="true" />
          }
          Send reset link
        </button>
      </form>

      <a routerLink="/sign-in" class="text-sm font-semibold text-primary hover:underline"
        >Back to sign in</a
      >
    </app-auth-layout>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForgotPasswordPage {
  private readonly api = inject(PasswordResetApi);

  protected readonly email = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.email],
  });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly sent = signal<string | null>(null);

  protected async send(): Promise<void> {
    if (this.email.invalid) {
      this.error.set('Enter your email.');
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    this.sent.set(null);
    try {
      await firstValueFrom(this.api.antiforgery());
      const answer = await firstValueFrom(this.api.request(this.email.value.trim()));
      this.sent.set(`${answer.message} Check your inbox, and your spam folder.`);
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
