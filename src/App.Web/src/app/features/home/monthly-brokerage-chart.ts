import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ChartData, ChartOptions } from 'chart.js';
import { BaseChartDirective, provideCharts, withDefaultRegisterables } from 'ng2-charts';

import { chartColours } from '../../shared/chart-theme';
import { brokerageChartOptions } from './brokerage-chart.options';
import { monthTag } from './home.format';
import { BrokerageMonth } from './home.models';

/**
 * REQ-HOME-001 section 3, "Month by month — brokerage vs target": a bar per month of net brokerage, a dashed target
 * line, a dotted red threshold line, and the area below the threshold shaded as the red zone.
 */
@Component({
  selector: 'app-monthly-brokerage-chart',
  imports: [BaseChartDirective],
  providers: [provideCharts(withDefaultRegisterables())],
  template: `
    <section
      class="flex flex-col gap-3 rounded-card border border-border bg-surface p-5"
      aria-label="Month by month — brokerage vs target"
    >
      <h2 class="text-sm font-semibold text-text-secondary">
        Month by month — brokerage vs target
      </h2>
      <div class="relative h-72">
        <canvas
          baseChart
          type="bar"
          [data]="data()"
          [options]="options"
          role="img"
          aria-label="Net brokerage each month against the target and threshold; the month table below has the same figures."
        ></canvas>
      </div>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MonthlyBrokerageChart {
  readonly months = input.required<BrokerageMonth[]>();

  private readonly colours = chartColours();
  protected readonly options: ChartOptions<'bar'> = brokerageChartOptions<'bar'>(this.colours);

  protected readonly data = computed<ChartData<'bar'>>(() => {
    const months = this.months();
    const colours = this.colours;
    const line = {
      type: 'line' as const,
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
          label: 'Target',
          data: months.map((month) => month.target),
          borderColor: colours.text,
          backgroundColor: colours.text,
          borderDash: [6, 4],
          order: 0,
        },
        {
          ...line,
          label: 'Threshold',
          data: months.map((month) => month.threshold),
          borderColor: colours.danger,
          backgroundColor: colours.danger,
          borderDash: [2, 3],
          order: 0,
        },
        {
          label: 'Deal-done brokerage',
          data: months.map((month) => month.net),
          backgroundColor: colours.accent,
          borderRadius: 4,
          pointStyle: 'rect',
          order: 1,
        },
        {
          ...line,
          label: 'Red zone — below threshold (no incentive)',
          data: months.map((month) => month.threshold),
          borderWidth: 0,
          borderColor: colours.dangerBg,
          backgroundColor: colours.dangerBg,
          fill: 'origin',
          pointStyle: 'rect',
          order: 2,
        },
      ],
    } as ChartData<'bar'>;
  });
}
