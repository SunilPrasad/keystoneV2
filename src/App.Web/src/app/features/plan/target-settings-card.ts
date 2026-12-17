import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';

import { monthLabel } from '../../shared/calendar';
import { money } from '../../shared/format';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { times } from './targets.format';
import { TargetSettings } from './targets.models';

/** What a settings change saves: three multiples of Pod Pay and the planning net per deal in rupees. */
export interface TargetSettingsValues {
  buildingFrom: number;
  targetMultiple: number;
  excellentFrom: number;
  planningNetPerDeal: number;
}

/**
 * REQ-PLAN-001 AC-6: the team's target settings, any planned change, and "Change target settings". The planning net
 * per deal (REQ-HOME-001 AC-5) is saved with them.
 * A change applies from the month shown on the page.
 */
@Component({
  selector: 'app-target-settings-card',
  imports: [ReactiveFormsModule, HlmButtonImports, HlmInputImports, HlmLabelImports, ErrorAlert],
  templateUrl: './target-settings-card.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TargetSettingsCard {
  readonly settings = input.required<TargetSettings>();
  readonly month = input.required<string>();
  /** False for a past month: its settings are fixed. */
  readonly editable = input(true);
  readonly editing = input(false);
  readonly busy = input(false);
  readonly error = input<string | null>(null);

  readonly edit = output<void>();
  readonly saved = output<TargetSettingsValues>();
  readonly cancelled = output<void>();

  protected readonly building = new FormControl('', { nonNullable: true });
  protected readonly multiple = new FormControl('', { nonNullable: true });
  protected readonly excellent = new FormControl('', { nonNullable: true });
  protected readonly planningNet = new FormControl('', { nonNullable: true });
  protected readonly typingError = signal<string | null>(null);

  /** Where the settings in force come from. */
  protected readonly since = computed(() => {
    const from = this.settings().fromMonth;
    return from ? `Since ${monthLabel(from)}` : 'The default for every team';
  });

  protected readonly times = times;
  protected readonly money = money;
  protected readonly monthLabel = monthLabel;

  /** Starts the form from the settings in force. */
  protected start(): void {
    const settings = this.settings();
    this.building.setValue(String(settings.buildingFrom));
    this.multiple.setValue(String(settings.targetMultiple));
    this.excellent.setValue(String(settings.excellentFrom));
    this.planningNet.setValue(String(settings.planningNetPerDeal));
    this.typingError.set(null);
    this.edit.emit();
  }

  /** Checks the values as the API does, so the message can say which rule fails. */
  protected save(): void {
    const buildingFrom = multipleIn(this.building.value);
    const targetMultiple = multipleIn(this.multiple.value);
    const excellentFrom = multipleIn(this.excellent.value);
    if (buildingFrom === null || targetMultiple === null || excellentFrom === null) {
      this.typingError.set(
        'Enter each value as a multiple of Pod Pay, like 7 or 7.5, not a rupee amount (up to 1000).',
      );
      return;
    }
    if (!(buildingFrom < targetMultiple && targetMultiple < excellentFrom)) {
      this.typingError.set(
        `Each value must be higher than the one before it: building from (${buildingFrom}×) below the target (${targetMultiple}×), and the target below excellent from (${excellentFrom}×).`,
      );
      return;
    }
    const planningNetPerDeal = rupeesIn(this.planningNet.value);
    if (planningNetPerDeal === null) {
      this.typingError.set('Enter the planning net per deal in rupees, above ₹0, like 20000.');
      return;
    }
    this.typingError.set(null);
    this.saved.emit({ buildingFrom, targetMultiple, excellentFrom, planningNetPerDeal });
  }
}

/** An amount above ₹0, to the paisa; otherwise null. */
function rupeesIn(text: string): number | null {
  const trimmed = text.trim().replaceAll(',', '');
  if (!/^\d+(\.\d{1,2})?$/.test(trimmed)) return null;
  const value = Number(trimmed);
  return value > 0 && value < 1_000_000_000_000 ? value : null;
}

/** A multiple above 0 and up to 1000, to two decimals, as the API accepts; otherwise null. */
function multipleIn(text: string): number | null {
  const trimmed = text.trim();
  if (!/^\d+(\.\d{1,2})?$/.test(trimmed)) return null;
  const value = Number(trimmed);
  return value > 0 && value <= 1000 ? value : null;
}
