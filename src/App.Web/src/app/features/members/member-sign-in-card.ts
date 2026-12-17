import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { ConfirmDialog } from '../../shared/ui/confirm-dialog';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { StatusChip } from '../../shared/ui/status-chip';
import { MembersApi } from './members.api';
import { MemberAccess, MemberSignIn } from './members.models';
import { canInvite, expiryText, lastSignInText, statusLabel, statusTone } from './sign-in-format';

/**
 * REQ-SETUP-005 on a member's page: invitation status, last sign-in, and for people with Manage logins the Invite,
 * Resend and Cancel buttons and the Active switch. Emits the new access after each change.
 */
@Component({
  selector: 'app-member-sign-in-card',
  imports: [HlmButtonImports, ConfirmDialog, ErrorAlert, StatusChip],
  template: `
    <section
      class="flex flex-col gap-4 rounded-card border border-border bg-surface p-5 md:p-7"
      aria-label="Sign-in"
    >
      <div class="flex items-center justify-between gap-3">
        <h2 class="text-lg font-semibold">Sign-in</h2>
        <app-status-chip [label]="statusLabel(signIn())" [tone]="statusTone(signIn())" />
      </div>
      <dl class="grid gap-3 text-sm md:grid-cols-2">
        <div>
          <dt class="text-text-muted">Last sign-in</dt>
          <dd class="text-body">{{ lastSignInText(signIn()) }}</dd>
        </div>
        @if (expiry(); as text) {
          <div>
            <dt class="text-text-muted">Invitation</dt>
            <dd class="text-body">{{ text }}</dd>
          </div>
        }
      </dl>
      @if (sent(); as message) {
        <p class="rounded-control bg-success-bg px-4 py-3 text-sm text-success" role="status">
          {{ message }}
        </p>
      }
      <app-error-alert [message]="error()" />

      @if (canManage()) {
        <div class="flex flex-wrap gap-2">
          @if (canInvite(signIn(), leftDate())) {
            <button
              hlmBtn
              type="button"
              class="h-11 px-5 text-body"
              [disabled]="busy()"
              (click)="invite()"
            >
              {{ signIn().status === 'Expired' ? 'Resend invitation' : 'Invite' }}
            </button>
          }
          @if (signIn().isActive && signIn().status === 'Invited') {
            <button
              hlmBtn
              variant="outline"
              type="button"
              class="h-11 px-5 text-body"
              [disabled]="busy()"
              (click)="invite()"
            >
              Resend invitation
            </button>
            <button
              hlmBtn
              variant="outline"
              type="button"
              class="h-11 px-5 text-body"
              [disabled]="busy()"
              (click)="cancelInvitation()"
            >
              Cancel invitation
            </button>
          }
        </div>

        <label class="flex min-h-11 items-center justify-between gap-4 border-t border-border pt-4">
          <span class="flex flex-col">
            <span class="text-body font-medium">Active</span>
            <span class="text-sm text-text-muted">
              @if (isMe()) {
                You can't make yourself inactive.
              } @else {
                Inactive members can't sign in.
              }
            </span>
          </span>
          <input
            type="checkbox"
            role="switch"
            class="size-6 shrink-0 accent-primary"
            [checked]="signIn().isActive"
            [disabled]="busy() || isMe()"
            [attr.aria-checked]="signIn().isActive"
            (change)="toggleActive($event)"
          />
        </label>
      }
    </section>

    <app-confirm-dialog
      [open]="confirmingInactive()"
      [title]="'Make ' + name() + ' inactive?'"
      [description]="
        name() +
        ' is signed out at once and can no longer sign in. You can make them active again later.'
      "
      confirmLabel="Make inactive"
      [busy]="busy()"
      (confirmed)="setActive(false)"
      (cancelled)="confirmingInactive.set(false)"
    />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemberSignInCard {
  private readonly api = inject(MembersApi);

  readonly memberId = input.required<string>();
  readonly name = input.required<string>();
  readonly signIn = input.required<MemberSignIn>();
  readonly leftDate = input<string | null>(null);
  readonly isMe = input(false);
  readonly canManage = input(false);
  readonly changed = output<MemberAccess>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly sent = signal<string | null>(null);
  protected readonly confirmingInactive = signal(false);
  protected readonly expiry = computed(() => expiryText(this.signIn()));

  protected readonly statusLabel = statusLabel;
  protected readonly statusTone = statusTone;
  protected readonly lastSignInText = lastSignInText;
  protected readonly canInvite = canInvite;

  protected invite(): Promise<void> {
    return this.run(this.api.invite(this.memberId()), `Invitation sent to ${this.name()}.`);
  }

  protected cancelInvitation(): Promise<void> {
    return this.run(
      this.api.cancelInvitation(this.memberId()),
      'Invitation cancelled. The link no longer works.',
    );
  }

  protected toggleActive(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.checked) {
      void this.setActive(true);
    } else {
      input.checked = true;
      this.confirmingInactive.set(true);
    }
  }

  protected setActive(active: boolean): Promise<void> {
    return this.run(this.api.setActive(this.memberId(), active), null);
  }

  private async run(request: Observable<MemberAccess>, success: string | null): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.sent.set(null);
    try {
      this.changed.emit(await firstValueFrom(request));
      this.sent.set(success);
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
      this.confirmingInactive.set(false);
    }
  }
}
