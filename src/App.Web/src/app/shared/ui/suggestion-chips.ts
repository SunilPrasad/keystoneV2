import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucidePlus } from '@ng-icons/lucide';

/** The suggestions not taken yet, ignoring capitals and spaces at either end. */
export function missingSuggestions(suggestions: string[], taken: string[]): string[] {
  const names = new Set(taken.map((name) => name.trim().toLowerCase()));
  return suggestions.filter((name) => !names.has(name.toLowerCase()));
}

/**
 * One-click name suggestions, such as common sales designations or roles. Shows only those not taken yet, and
 * nothing at all once every one is taken. Picking one only emits its name: the page adds it.
 */
@Component({
  selector: 'app-suggestion-chips',
  imports: [NgIcon],
  providers: [provideIcons({ lucidePlus })],
  template: `
    @if (names().length > 0) {
      <section class="flex flex-col gap-3" [attr.aria-label]="title()">
        <h2 class="text-sm font-semibold text-text-secondary">{{ title() }}</h2>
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
export class SuggestionChips {
  readonly title = input.required<string>();
  readonly suggestions = input.required<string[]>();
  readonly taken = input.required<string[]>();
  readonly busy = input(false);
  readonly picked = output<string>();

  protected readonly names = computed(() => missingSuggestions(this.suggestions(), this.taken()));
}
