import { ChangeDetectionStrategy, Component } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideBuilding2 } from '@ng-icons/lucide';

/**
 * The page around signing in, joining and resetting a password: the Keystone mark and one card, full width on a
 * phone (REQ-PLAT-003, REQ-SETUP-005, REQ-SETUP-006).
 */
@Component({
  selector: 'app-auth-layout',
  imports: [NgIcon],
  providers: [provideIcons({ lucideBuilding2 })],
  template: `
    <div
      class="flex min-h-dvh items-start justify-center bg-surface px-6 pt-18 pb-8 md:items-center md:bg-bg md:pt-8"
    >
      <div
        class="flex w-full max-w-sm flex-col gap-8 md:rounded-card md:border md:border-border md:bg-surface md:p-8"
      >
        <div class="flex items-center gap-2.5">
          <div class="flex size-9 items-center justify-center rounded-lg bg-accent text-surface">
            <ng-icon name="lucideBuilding2" size="20" aria-hidden="true" />
          </div>
          <span class="text-xl font-bold tracking-tight">Keystone</span>
        </div>
        <ng-content />
      </div>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuthLayout {}
