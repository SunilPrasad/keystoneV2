import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ChartData, ChartOptions } from 'chart.js';
import { BaseChartDirective, provideCharts, withDefaultRegisterables } from 'ng2-charts';

import { chartColours } from '../../shared/chart-theme';
import { brokerageChartOptions } from './brokerage-chart.options';
import { monthTag, shortMoney, signedShortMoney } from './home.format';
import { BrokerageMonth } from './home.models';

/**
 * REQ-HOME-001 section 4, "Cumulative — brokerage vs target": running totals of actual, target and excellent, with
 * the area below the cumulative threshold shaded as the red zone. The gap is actual − target at the last closed month.
 */
@Component({
  selector: 'app-cumulative-brokerage-chart',
  imports: [BaseChartDirective],
  providers: [provideCharts(withDefaultRegisterables())],
  template: `
    <section
      class="flex flex-col gap-3 rounded-card border border-border bg-surface p-5"
      aria-label="Cumulative — brokerage vs target"
    >
      <div class="flex flex-col gap-1">
        <h2 class="text-sm font-semibold text-text-secondary">Cumulative — brokerage vs target</h2>
        <p class="text-sm text-text-muted">{{ summary() }}</p>
      </div>
      <div class="relative h-72">
        <canvas
          baseChart
          type="line"
          [data]="data()"
          [options]="options"
          role="img"
          aria-label="Running total of net brokerage against the running target, threshold and excellent."
        ></canvas>
      </div>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CumulativeBrokerageChart {
  readonly months = input.required<BrokerageMonth[]>();
  readonly yearTarget = input.required<number>();
  /** The last closed month, or the reporting month in the year's first month. */
  readonly gapMonth = input.required<string>();

  private readonly colours = chartColours();
  protected readonly options: ChartOptions<'line'> = brokerageChartOptions<'line'>(this.colours);

  protected readonly summary = computed(() => {
    const row = this.months().find((month) => month.month === this.gapMonth());
    const gap = row?.cumulativeNet == null ? null : row.cumulativeNet - row.cumulativeTarget;
    const target = `FY target ${shortMoney(this.yearTarget())}`;
    return gap === null
      ? target
      : `${target} · gap at ${monthTag(this.gapMonth())}: ${signedShortMoney(gap)}`;
  });

  protected readonly data = computed<ChartData<'line'>>(() => {
    const months = this.months();
    const colours = this.colours;
    const line = {
      pointRadius: 0,
      pointStyle: 'line' as const,
      borderWidth: 2,
      fill: false,
      tension: 0,
    };
    return {
      labels: months.map((month) => monthTag(month.month)),
      datasets: [
        {
          ...line,
          label: 'Actual (cumulative)',
          data: months.map((month) => month.cumulativeNet),
          borderColor: colours.accent,
          backgroundColor: colours.accent,
          borderWidth: 3,
          order: 0,
        },
        {
          ...line,
          label: 'Target (cumulative)',
          data: months.map((month) => month.cumulativeTarget),
          borderColor: colours.text,
          backgroundColor: colours.text,
          borderDash: [6, 4],
          order: 1,
        },
        {
          ...line,
          label: 'Excellent (cumulative)',
          data: months.map((month) => month.cumulativeExcellent),
          borderColor: colours.success,
          backgroundColor: colours.success,
          borderDash: [2, 3],
          order: 1,
        },
        {
          ...line,
          label: 'Red zone — below threshold (no incentive)',
          data: months.map((month) => month.cumulativeThreshold),
          borderColor: colours.danger,
          backgroundColor: colours.dangerBg,
          borderDash: [2, 3],
          borderWidth: 1,
          fill: 'origin',
          pointStyle: 'rect',
          order: 2,
        },
      ],
    };
  });
}
