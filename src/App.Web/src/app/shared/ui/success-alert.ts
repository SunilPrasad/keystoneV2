import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleCheck } from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';

/** A green "done" box with a tick; shows nothing while the message is empty (design system: feedback). */
@Component({
  selector: 'app-success-alert',
  imports: [NgIcon, HlmAlertImports],
  providers: [provideIcons({ lucideCircleCheck })],
  template: `
    @if (message(); as text) {
      <div hlmAlert variant="success">
        <ng-icon name="lucideCircleCheck" aria-hidden="true" />
        <p hlmAlertDescription>{{ text }}</p>
      </div>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SuccessAlert {
  readonly message = input<string | null>(null);
}
