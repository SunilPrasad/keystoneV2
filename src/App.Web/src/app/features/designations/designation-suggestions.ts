import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucidePlus } from '@ng-icons/lucide';

/** One-click suggestions of common sales titles the company doesn't have yet. */
@Component({
  selector: 'app-designation-suggestions',
  imports: [NgIcon],
  providers: [provideIcons({ lucidePlus })],
  template: `
    @if (names().length > 0) {
      <section class="flex flex-col gap-3" aria-label="Suggestions">
        <h2 class="text-sm font-semibold text-text-secondary">Common sales designations</h2>
        <ul class="flex flex-wrap gap-2">
          @for (name of names(); track name) {
            <li>
              <button
                type="button"
                class="flex min-h-11 items-center gap-1.5 rounded-full border border-border bg-surface px-4 text-sm font-medium text-text hover:bg-surface-subtle disabled:opacity-50"
                [attr.aria-label]="'Add ' + name"
                [disabled]="busy()"
                (click)="picked.emit(name)"
              >
                <ng-icon name="lucidePlus" size="16" aria-hidden="true" />
                {{ name }}
              </button>
            </li>
          }
        </ul>
      </section>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DesignationSuggestions {
  readonly names = input.required<string[]>();
  readonly busy = input(false);
  readonly picked = output<string>();
}
