import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { monthLabel } from '../../shared/calendar';
import { money } from '../../shared/format';
import { DealTotals } from './deals.models';

/** REQ-DEAL-001 AC-5: the month's net brokerage, deals rented and average net per deal. */
@Component({
  selector: 'app-deal-tiles',
  template: `
    <div class="grid gap-3 sm:grid-cols-3" role="list" aria-label="This month's deals">
      <div
        role="listitem"
        class="flex flex-col gap-1 rounded-card border border-border bg-surface p-5"
      >
        <span class="text-sm font-semibold text-text-secondary">Net brokerage</span>
        <span class="text-2xl font-semibold tabular-nums">{{ money(totals().netBrokerage) }}</span>
        <span class="text-sm text-text-muted">Deals done in {{ monthLabel(month()) }}</span>
      </div>
      <div
        role="listitem"
        class="flex flex-col gap-1 rounded-card border border-border bg-surface p-5"
      >
        <span class="text-sm font-semibold text-text-secondary">Deals rented</span>
        <span class="text-2xl font-semibold tabular-nums">{{ totals().dealsRented }}</span>
        <span class="text-sm text-text-muted">Service deals included</span>
      </div>
      <div
        role="listitem"
        class="flex flex-col gap-1 rounded-card border border-border bg-surface p-5"
      >
        <span class="text-sm font-semibold text-text-secondary">Average net per deal</span>
        <span class="text-2xl font-semibold tabular-nums">{{
          totals().averageNet === null ? '—' : money(totals().averageNet)
        }}</span>
        <span class="text-sm text-text-muted">Net brokerage ÷ deals rented</span>
      </div>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DealTiles {
  readonly totals = input.required<DealTotals>();
  readonly month = input.required<string>();

  protected readonly money = money;
  protected readonly monthLabel = monthLabel;
}
