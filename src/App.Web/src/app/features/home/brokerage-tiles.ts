import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { monthTag, percent, shortMoney, signedShortMoney, zoneClass } from './home.format';
import { BrokerageMonth, BrokerageTiles as TileValues, TillDate } from './home.models';

/** One tile: its name, value, the line under it and how to colour the value. */
interface Tile {
  name: string;
  value: string;
  note: string;
  tone: 'plain' | 'ahead' | 'behind' | 'zone';
}

/** REQ-HOME-001 section 2, the tiles, with the PDF's names. */
@Component({
  selector: 'app-brokerage-tiles',
  template: `
    <section class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4" aria-label="Brokerage tiles">
      @for (tile of tiles(); track tile.name) {
        <div class="flex flex-col gap-1 rounded-card border border-border bg-surface p-4">
          <span class="text-sm font-semibold tracking-wide text-text-secondary uppercase">{{
            tile.name
          }}</span>
          @if (tile.tone === 'zone') {
            <span
              class="w-fit rounded-control px-2 py-0.5 text-lg font-semibold"
              [class]="zoneClasses()"
              >{{ tile.value }}</span
            >
          } @else {
            <span
              class="text-2xl font-semibold tabular-nums"
              [class.text-success]="tile.tone === 'ahead'"
              [class.text-danger]="tile.tone === 'behind'"
              >{{ tile.value }}</span
            >
          }
          <span class="text-sm text-text-muted">{{ tile.note }}</span>
        </div>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BrokerageTiles {
  readonly values = input.required<TileValues>();
  readonly tillDate = input.required<TillDate>();
  /** The reporting month's row, for its threshold and excellent. */
  readonly monthRow = input.required<BrokerageMonth>();

  protected readonly zoneClasses = computed(() => zoneClass(this.values().zone));

  protected readonly tiles = computed<Tile[]>(() => {
    const tiles = this.values();
    const card = this.tillDate();
    const row = this.monthRow();
    const weeklyOff = card.weeklyOff ? ` (${card.weeklyOff} off)` : '';
    const current = tiles.currentRunRate;
    return [
      {
        name: `${monthTag(row.month)} deal-done brokerage`,
        value: shortMoney(tiles.monthNet),
        note: `vs target ${shortMoney(card.monthTarget)} · ${percent(tiles.monthPercentOfTarget)}`,
        tone: 'plain',
      },
      {
        name: 'Pod zone',
        value: tiles.zone ?? '—',
        note: `building from ${shortMoney(row.threshold)} · target ${shortMoney(row.target)} · excellent from ${shortMoney(row.excellent)}`,
        tone: 'zone',
      },
      {
        name: 'MTD pace',
        value: signedShortMoney(card.mtdPending),
        note: `${shortMoney(card.monthTarget)} for the month · expected by working day ${card.workingDaysDone} of ${card.workingDaysInMonth}${weeklyOff}`,
        tone: card.mtdPending >= 0 ? 'ahead' : 'behind',
      },
      {
        name: 'Still needed this month',
        value: shortMoney(tiles.stillNeeded),
        note: `≈ ${tiles.dealsNeeded} ${tiles.dealsNeeded === 1 ? 'deal' : 'deals'} at ${shortMoney(tiles.planningNetPerDeal)} · ${tiles.workingDaysLeft} working days left`,
        tone: 'plain',
      },
      {
        name: 'YTD vs target (closed months)',
        value: signedShortMoney(tiles.closedVariance),
        note: card.closedThrough
          ? `${shortMoney(tiles.closedNet)} of ${shortMoney(tiles.closedTarget)} through ${monthTag(card.closedThrough)}`
          : 'No closed months yet this year',
        tone: tiles.closedVariance >= 0 ? 'ahead' : 'behind',
      },
      {
        name: 'Required run-rate',
        value: `${shortMoney(tiles.requiredRunRate)}/mo`,
        note: `for ${tiles.monthsLeft} ${tiles.monthsLeft === 1 ? 'month' : 'months'} to reach FY ${shortMoney(tiles.yearTarget)} · current ${current === null ? 'not known yet' : `${shortMoney(current)}/mo`} (avg of last 3 reported)`,
        tone: tiles.requiredAboveCurrent ? 'behind' : 'plain',
      },
      {
        name: 'FY landing at current run-rate',
        value: tiles.landing === null ? '—' : shortMoney(tiles.landing),
        note: `FY target ${shortMoney(tiles.yearTarget)}`,
        tone:
          tiles.landing === null ? 'plain' : tiles.landing >= tiles.yearTarget ? 'ahead' : 'behind',
      },
    ];
  });
}
