import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideLoaderCircle } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { Session } from '../../core/session';
import { AuthLayout } from '../../shared/ui/auth-layout';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { PasswordField } from '../../shared/ui/password-field';
import { Invitation, InvitationsApi } from './invitations.api';

/**
 * REQ-SETUP-005 AC-3 and AC-4: opened from the invitation email. The person sees their fixed email, chooses a
 * password and is signed in. A used, cancelled or expired link shows the API's message.
 */
@Component({
  selector: 'app-accept-invitation-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    ErrorAlert,
    AuthLayout,
    PasswordField,
  ],
  providers: [provideIcons({ lucideLoaderCircle })],
  templateUrl: './accept-invitation-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AcceptInvitationPage implements OnInit {
  private readonly api = inject(InvitationsApi);
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  /** From the route: /invitation/:token. */
  readonly token = input.required<string>();

  protected readonly invitation = signal<Invitation | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly password = new FormControl('', { nonNullable: true });

  async ngOnInit(): Promise<void> {
    try {
      this.invitation.set(await firstValueFrom(this.api.open(this.token())));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  protected async join(): Promise<void> {
    const invitation = this.invitation();
    if (invitation === null) {
      return;
    }

    if (this.password.value.length < invitation.minimumPasswordLength) {
      this.error.set(
        `Choose a password of at least ${invitation.minimumPasswordLength} characters.`,
      );
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.api.antiforgery());
      await firstValueFrom(this.api.accept(this.token(), this.password.value));
      await this.session.load();
      await this.router.navigate(['/']);
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
