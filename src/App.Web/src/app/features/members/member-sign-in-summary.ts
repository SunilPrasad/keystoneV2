import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { HlmButtonImports } from '@spartan-ng/helm/button';

import { StatusChip } from '../../shared/ui/status-chip';
import { MemberSignIn } from './members.models';
import { canInvite, lastSignInText, statusLabel, statusTone } from './sign-in-format';

/**
 * REQ-SETUP-005 on the members list: status chip and last sign-in (AC-11), with an Invite button for people with
 * Manage logins when the member can be invited.
 */
@Component({
  selector: 'app-member-sign-in-summary',
  imports: [HlmButtonImports, StatusChip],
  template: `
    <span class="flex flex-wrap items-center gap-2">
      <app-status-chip [label]="statusLabel(signIn())" [tone]="statusTone(signIn())" />
      <span class="text-xs text-text-muted">Last sign-in: {{ lastSignInText(signIn()) }}</span>
      @if (canManage() && canInvite(signIn(), leftDate())) {
        <button
          hlmBtn
          variant="outline"
          type="button"
          class="h-11 px-4 text-sm"
          [attr.aria-label]="'Invite ' + name()"
          [disabled]="busy()"
          (click)="$event.preventDefault(); $event.stopPropagation(); invite.emit()"
        >
          Invite
        </button>
      }
    </span>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemberSignInSummary {
  readonly name = input.required<string>();
  readonly signIn = input.required<MemberSignIn>();
  readonly leftDate = input<string | null>(null);
  readonly canManage = input(false);
  readonly busy = input(false);
  readonly invite = output();

  protected readonly statusLabel = statusLabel;
  protected readonly statusTone = statusTone;
  protected readonly lastSignInText = lastSignInText;
  protected readonly canInvite = canInvite;
}
