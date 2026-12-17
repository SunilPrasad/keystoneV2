import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { money } from '../../shared/format';
import { monthLabel } from '../../shared/calendar';
import { shortMoney } from './home.format';
import { DealMix } from './home.models';

/** REQ-HOME-001 section 6, "Deal mix this month": the reporting month's deals by type, and the Release margin. */
@Component({
  selector: 'app-deal-mix-table',
  template: `
    <section class="flex flex-col gap-3" aria-label="Deal mix">
      <h2 class="text-sm font-semibold text-text-secondary">
        Deal mix · {{ monthLabel(month()) }}
      </h2>
      @if (mix().all.deals === 0) {
        <p
          class="rounded-card border border-dashed border-border-strong px-6 py-8 text-center text-sm text-text-muted"
        >
          No deals in {{ monthLabel(month()) }} yet.
        </p>
      } @else {
        <div class="overflow-x-auto rounded-card border border-border bg-surface">
          <table class="w-full text-left text-sm">
            <thead class="bg-surface-subtle text-text-secondary">
              <tr>
                <th scope="col" class="px-4 py-3 font-semibold uppercase">Type</th>
                <th scope="col" class="px-4 py-3 text-right font-semibold uppercase">Deals</th>
                <th scope="col" class="px-4 py-3 text-right font-semibold uppercase">Net ₹</th>
                <th scope="col" class="px-4 py-3 text-right font-semibold uppercase">Avg net</th>
              </tr>
            </thead>
            <tbody class="divide-y divide-border">
              @for (row of mix().types; track row.label) {
                <tr>
                  <th scope="row" class="px-4 py-3 font-semibold whitespace-nowrap">
                    {{ row.label }}
                  </th>
                  <td class="px-4 py-3 text-right tabular-nums">{{ row.deals }}</td>
                  <td class="px-4 py-3 text-right tabular-nums">{{ money(row.net) }}</td>
                  <td class="px-4 py-3 text-right tabular-nums">{{ average(row.averageNet) }}</td>
                </tr>
              }
            </tbody>
            <tfoot class="border-t-2 border-border-strong font-semibold">
              <tr>
                <th scope="row" class="px-4 py-3">{{ mix().all.label }}</th>
                <td class="px-4 py-3 text-right tabular-nums">{{ mix().all.deals }}</td>
                <td class="px-4 py-3 text-right tabular-nums">{{ money(mix().all.net) }}</td>
                <td class="px-4 py-3 text-right tabular-nums">
                  {{ average(mix().all.averageNet) }}
                </td>
              </tr>
            </tfoot>
          </table>
        </div>
        <p class="text-sm text-text-muted">{{ releaseNote() }}</p>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DealMixTable {
  readonly mix = input.required<DealMix>();
  /** The reporting month. */
  readonly month = input.required<string>();

  /** "Release deals this month: 1 · margin given away ≈ ₹18k (the other half)". */
  protected readonly releaseNote = computed(() => {
    const mix = this.mix();
    const margin =
      mix.releaseDeals > 0
        ? ` · margin given away ≈ ${shortMoney(mix.releaseMarginGivenAway)} (the other half)`
        : '';
    return `Release deals this month: ${mix.releaseDeals}${margin}`;
  });

  protected readonly money = money;
  protected readonly monthLabel = monthLabel;

  protected average(value: number | null): string {
    return value === null ? '—' : money(value);
  }
}
