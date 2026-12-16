import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleAlert } from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';

/** A red error box; shows nothing while the message is empty (design system: feedback). */
@Component({
  selector: 'app-error-alert',
  imports: [NgIcon, HlmAlertImports],
  providers: [provideIcons({ lucideCircleAlert })],
  template: `
    @if (message(); as text) {
      <div hlmAlert variant="destructive">
        <ng-icon name="lucideCircleAlert" aria-hidden="true" />
        <p hlmAlertDescription>{{ text }}</p>
      </div>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ErrorAlert {
  readonly message = input<string | null>(null);
}
