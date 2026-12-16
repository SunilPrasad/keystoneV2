import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { BrnAlertDialogContent } from '@spartan-ng/brain/alert-dialog';
import { HlmAlertDialogImports } from '@spartan-ng/helm/alert-dialog';

/**
 * Asks the user to confirm an action before it runs (design system: shared confirm dialog).
 * Open it by setting `open`; it emits `confirmed` or `cancelled`, and the caller closes it.
 */
@Component({
  selector: 'app-confirm-dialog',
  imports: [BrnAlertDialogContent, HlmAlertDialogImports],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <hlm-alert-dialog [state]="open() ? 'open' : 'closed'" (closed)="cancelled.emit()">
      <hlm-alert-dialog-content *brnAlertDialogContent class="shadow-lg">
        <hlm-alert-dialog-header>
          <h2 hlmAlertDialogTitle class="text-lg font-semibold">{{ title() }}</h2>
          <p hlmAlertDialogDescription class="text-body text-text-secondary">
            {{ description() }}
          </p>
        </hlm-alert-dialog-header>
        <hlm-alert-dialog-footer>
          <button hlmAlertDialogCancel class="h-11 px-5 text-body">Cancel</button>
          <button
            hlmAlertDialogAction
            class="h-11 px-5 text-body"
            [disabled]="busy()"
            (click)="confirmed.emit()"
          >
            {{ confirmLabel() }}
          </button>
        </hlm-alert-dialog-footer>
      </hlm-alert-dialog-content>
    </hlm-alert-dialog>
  `,
})
export class ConfirmDialog {
  readonly open = input(false);
  readonly title = input.required<string>();
  readonly description = input.required<string>();
  readonly confirmLabel = input.required<string>();
  readonly busy = input(false);

  readonly confirmed = output();
  readonly cancelled = output();
}
