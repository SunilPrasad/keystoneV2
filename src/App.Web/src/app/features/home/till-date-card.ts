import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { monthTag, percent, shortMoney, signedShortMoney } from './home.format';
import { TillDate } from './home.models';

/** One figure on the card: its name, value, the line under it and how to colour it. */
interface Figure {
  name: string;
  value: string;
  note: string;
  tone: 'plain' | 'ahead' | 'behind';
}

/**
 * REQ-HOME-001 section 1, the till-date card: this month against the pace target, and the year to date against the
 * closed months' targets plus this month's pace target.
 */
@Component({
  selector: 'app-till-date-card',
  template: `
    <section
      class="grid gap-px overflow-hidden rounded-card border border-border bg-border sm:grid-cols-3"
      aria-label="Till date"
    >
      @for (figure of figures(); track figure.name) {
        <div class="flex flex-col gap-1 bg-surface p-4">
          <span class="text-sm font-semibold tracking-wide text-text-secondary uppercase">{{
            figure.name
          }}</span>
          <span
            class="text-2xl font-semibold tabular-nums"
            [class.text-success]="figure.tone === 'ahead'"
            [class.text-danger]="figure.tone === 'behind'"
            >{{ figure.value }}</span
          >
          <span class="text-sm text-text-muted">{{ figure.note }}</span>
        </div>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TillDateCard {
  readonly tillDate = input.required<TillDate>();
  /** The reporting month. */
  readonly month = input.required<string>();
  /** False for a past reporting month, which counts in full. */
  readonly isCurrentMonth = input.required<boolean>();

  protected readonly figures = computed<Figure[]>(() => {
    const card = this.tillDate();
    const month = monthTag(this.month());
    const weeklyOff = card.weeklyOff ? ` (${card.weeklyOff} off)` : '';
    const closed = card.closedFrom
      ? `${monthTag(card.closedFrom)} – ${monthTag(card.closedThrough ?? card.closedFrom)} in full + `
      : '';
    return [
      {
        name: 'MTD target (pace)',
        value: shortMoney(card.paceTarget),
        note: `${shortMoney(card.monthTarget)} for the month · expected by working day ${card.workingDaysDone} of ${card.workingDaysInMonth}${weeklyOff}`,
        tone: 'plain',
      },
      {
        name: 'MTD done',
        value: shortMoney(card.mtdDone),
        note: `${percent(card.mtdPercentOfPace)} of the pace target`,
        tone: 'plain',
      },
      pending('MTD pending', card.mtdPending, 'the pace'),
      {
        name: 'YTD target',
        value: shortMoney(card.ytdTarget),
        note: `deal-done brokerage, ${closed}${month} ${this.isCurrentMonth() ? 'to date' : 'in full'}`,
        tone: 'plain',
      },
      {
        name: 'Done',
        value: shortMoney(card.ytdDone),
        note: `${percent(card.ytdPercent)} of the YTD target`,
        tone: 'plain',
      },
      pending('YTD pending', card.ytdPending, 'the YTD target'),
    ];
  });
}

/** Done − target: green and "ahead of" when at or above it, red and "behind" when below. */
function pending(name: string, amount: number, against: string): Figure {
  const ahead = amount >= 0;
  return {
    name,
    value: signedShortMoney(amount),
    note: `${shortMoney(Math.abs(amount))} deal-done brokerage ${ahead ? 'ahead of' : 'behind'} ${against}`,
    tone: ahead ? 'ahead' : 'behind',
  };
}
