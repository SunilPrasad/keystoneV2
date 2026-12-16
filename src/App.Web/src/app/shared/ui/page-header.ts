import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Page title with an optional breadcrumb line above it and actions on the right (design system: layout). */
@Component({
  selector: 'app-page-header',
  template: `
    <div class="mb-6 flex flex-wrap items-end justify-between gap-4">
      <div class="flex flex-col gap-1">
        @if (crumb()) {
          <span class="text-sm text-text-muted">{{ crumb() }}</span>
        }
        <h1 class="text-2xl font-bold tracking-tight">{{ title() }}</h1>
      </div>
      <div class="flex flex-wrap gap-2.5"><ng-content /></div>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PageHeader {
  readonly title = input.required<string>();
  readonly crumb = input<string>();
}
