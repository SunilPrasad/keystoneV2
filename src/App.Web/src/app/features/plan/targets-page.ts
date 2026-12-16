import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleAlert, lucideInfo, lucideTriangleAlert } from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { Option, monthLabel, shiftMonth, upcomingMonths } from '../../shared/calendar';
import { PageHeader } from '../../shared/ui/page-header';
import { money } from '../members/member-format';
import { TargetsApi } from './targets.api';
import { PodTarget, Targets } from './targets.models';

/** What is being edited: one pod's override, the team's override, or the team's settings. */
type Editing = { kind: 'pod'; pod: PodTarget } | { kind: 'team' } | { kind: 'settings' } | null;

/**
 * REQ-PLAN-001: Plan › Pod targets. Each pod's target is the team's multiple × its Pod Pay, unless overridden.
 * Targets change for this month or later only; the API decides what the viewer may see and change.
 */
@Component({
  selector: 'app-targets-page',
  imports: [
    NgTemplateOutlet,
    ReactiveFormsModule,
    NgIcon,
    HlmAlertImports,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    HlmNativeSelectImports,
    PageHeader,
  ],
  providers: [provideIcons({ lucideCircleAlert, lucideInfo, lucideTriangleAlert })],
  templateUrl: './targets-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TargetsPage implements OnInit {
  private readonly api = inject(TargetsApi);

  protected readonly screen = signal<Targets | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly editing = signal<Editing>(null);

  protected readonly teamControl = new FormControl('', { nonNullable: true });
  protected readonly monthControl = new FormControl('', { nonNullable: true });
  protected readonly amount = new FormControl('', { nonNullable: true });
  protected readonly multiple = new FormControl('', { nonNullable: true });
  protected readonly building = new FormControl('', { nonNullable: true });
  protected readonly excellent = new FormControl('', { nonNullable: true });

  protected readonly money = money;
  protected readonly monthLabel = monthLabel;

  /** The past year (read-only) and the coming year. */
  protected readonly months = computed<Option<string>[]>(() => {
    const current = this.screen()?.currentMonth;
    if (!current) return [];
    return upcomingMonths(shiftMonth(current, -12), 25).map((option) => ({
      value: option.value,
      label: option.value === current ? `${option.label} (this month)` : option.label,
    }));
  });

  protected readonly showPodPay = computed(
    () => this.screen()?.pods.some((pod) => pod.podPay !== null) ?? false,
  );

  protected readonly canSetAnyPod = computed(
    () => this.screen()?.pods.some((pod) => pod.canSet) ?? false,
  );

  async ngOnInit(): Promise<void> {
    try {
      this.show(await firstValueFrom(this.api.get(null, null)));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  protected async choose(): Promise<void> {
    this.editing.set(null);
    this.error.set(null);
    try {
      this.show(
        await firstValueFrom(this.api.get(this.teamControl.value, this.monthControl.value)),
      );
    } catch (error) {
      this.error.set(problemMessage(error));
    }
  }

  protected times(multiple: number): string {
    return `${Number(multiple)}×`;
  }

  protected editPod(pod: PodTarget): void {
    this.amount.setValue(pod.override === null ? '' : String(pod.override));
    this.startEditing({ kind: 'pod', pod });
  }

  protected editTeam(): void {
    const team = this.screen()?.team;
    this.amount.setValue(team?.override == null ? '' : String(team.override));
    this.startEditing({ kind: 'team' });
  }

  protected editSettings(): void {
    const screen = this.screen();
    const settings = screen?.settings;
    if (!screen || !settings) return;
    this.multiple.setValue(String(settings.targetMultiple));
    this.building.setValue(String(settings.buildingFrom));
    this.excellent.setValue(String(settings.excellentFrom));
    this.startEditing({ kind: 'settings' });
  }

  protected cancel(): void {
    this.error.set(null);
    this.editing.set(null);
  }

  /** Saves the override typed in; an empty box clears it. */
  protected saveOverride(clear = false): Promise<void> {
    const screen = this.screen();
    const editing = this.editing();
    if (!screen || !editing || editing.kind === 'settings') return Promise.resolve();
    const text = this.amount.value.trim();
    const amount = clear || text === '' ? null : Number(text);
    if (amount !== null && !Number.isFinite(amount)) {
      this.error.set('Enter a target of ₹0 or more, to the paisa.');
      return Promise.resolve();
    }
    return this.run(
      editing.kind === 'pod'
        ? this.api.setPodOverride(editing.pod.podId, screen.month, amount)
        : this.api.setTeamOverride(screen.teamId ?? '', screen.month, amount),
    );
  }

  protected saveSettings(): Promise<void> {
    const screen = this.screen();
    if (!screen?.teamId) return Promise.resolve();
    const building = this.multipleIn(this.building.value);
    const target = this.multipleIn(this.multiple.value);
    const excellent = this.multipleIn(this.excellent.value);
    if (building === null || target === null || excellent === null) {
      this.error.set(
        'Enter each value as a multiple of Pod Pay, like 7 or 7.5, not a rupee amount (up to 1000).',
      );
      return Promise.resolve();
    }
    if (!(building < target && target < excellent)) {
      this.error.set(
        `Each value must be higher than the one before it: building from (${building}×) below the target (${target}×), and the target below excellent from (${excellent}×).`,
      );
      return Promise.resolve();
    }
    return this.run(
      this.api.changeSettings(screen.teamId, screen.month, target, building, excellent),
    );
  }

  /** A multiple above 0 and up to 1000, to two decimals, as the API accepts; otherwise null. */
  private multipleIn(text: string): number | null {
    const trimmed = text.trim();
    if (!/^\d+(\.\d{1,2})?$/.test(trimmed)) return null;
    const value = Number(trimmed);
    return value > 0 && value <= 1000 ? value : null;
  }

  private startEditing(editing: Editing): void {
    this.error.set(null);
    this.editing.set(editing);
  }

  private show(screen: Targets): void {
    this.screen.set(screen);
    this.teamControl.setValue(screen.teamId ?? '', { emitEvent: false });
    this.monthControl.setValue(screen.month, { emitEvent: false });
  }

  private async run(call: Observable<Targets>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.show(await firstValueFrom(call));
      this.editing.set(null);
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
