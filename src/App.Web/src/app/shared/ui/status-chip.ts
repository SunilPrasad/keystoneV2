import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Design system: a status pill. Colour always comes with a word, never alone. */
export type StatusTone = 'accent' | 'success' | 'warning' | 'neutral';

const tones: Record<StatusTone, string> = {
  accent: 'bg-accent-tint text-accent-dark',
  success: 'bg-success-bg text-success',
  warning: 'bg-warning-bg text-warning',
  neutral: 'bg-neutral-bg text-text-secondary',
};

@Component({
  selector: 'app-status-chip',
  template: `<span
    class="inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-medium whitespace-nowrap"
    [class]="toneClass()"
    >{{ label() }}</span
  >`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusChip {
  readonly label = input.required<string>();
  readonly tone = input<StatusTone>('neutral');

  protected readonly toneClass = computed(() => tones[this.tone()]);
}
