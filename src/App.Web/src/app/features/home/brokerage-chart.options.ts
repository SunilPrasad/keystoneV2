import { ChartOptions, ChartType, TooltipItem } from 'chart.js';

import { money } from '../../shared/format';
import { ChartColours } from '../../shared/chart-theme';
import { shortMoney } from './home.format';

/**
 * What both Home charts share, so they read alike: rupee axis in lakhs, one tooltip for the whole month with exact
 * amounts, and a legend under the chart that shows each line's style.
 */
export function brokerageChartOptions<T extends ChartType>(colours: ChartColours): ChartOptions<T> {
  return {
    responsive: true,
    maintainAspectRatio: false,
    interaction: { mode: 'index', intersect: false },
    plugins: {
      legend: {
        position: 'bottom',
        // Each dataset sets its own pointStyle: 'line' for lines, 'rect' for bars and shaded areas.
        labels: {
          usePointStyle: true,
          boxHeight: 8,
          pointStyleWidth: 24,
          color: colours.textMuted,
          padding: 16,
        },
      },
      tooltip: {
        callbacks: {
          label: (item: TooltipItem<ChartType>) =>
            item.raw === null || item.raw === undefined
              ? ''
              : `${item.dataset.label ?? ''}: ${money(Number(item.raw))}`,
        },
      },
    },
    scales: {
      x: { grid: { display: false }, ticks: { color: colours.textMuted } },
      y: {
        beginAtZero: true,
        // Keeps the axis readable in rupees when a team has no targets or deals yet.
        suggestedMax: 1_00_000,
        grid: { color: colours.border },
        ticks: { color: colours.textMuted, callback: (value) => shortMoney(Number(value)) },
      },
    },
  } as ChartOptions<T>;
}
