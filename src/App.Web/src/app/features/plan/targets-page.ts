import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideInfo } from '@ng-icons/lucide';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { Option, monthLabel, shiftMonth, upcomingMonths } from '../../shared/calendar';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { PageHeader } from '../../shared/ui/page-header';
import { PodOverride, PodTargetsTable } from './pod-targets-table';
import { TargetMultiples, TargetSettingsCard } from './target-settings-card';
import { TargetsApi } from './targets.api';
import { PodTarget, Targets } from './targets.models';
import { TeamTargetCard } from './team-target-card';

/** What is being edited: one pod's target, the team's target, or the team's settings. */
type Editing = { kind: 'pod'; pod: PodTarget } | { kind: 'team' } | { kind: 'settings' } | null;

/**
 * REQ-PLAN-001: Plan › Pod targets. The page loads one team and month and saves changes; each section is its own
 * component (team target card, target settings card, pods table). The API decides what the viewer may see and change.
 */
@Component({
  selector: 'app-targets-page',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmLabelImports,
    HlmNativeSelectImports,
    ErrorAlert,
    PageHeader,
    PodTargetsTable,
    TargetSettingsCard,
    TeamTargetCard,
  ],
  providers: [provideIcons({ lucideInfo })],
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

  protected readonly editingPod = computed(() => {
    const editing = this.editing();
    return editing?.kind === 'pod' ? editing.pod : null;
  });

  async ngOnInit(): Promise<void> {
    try {
      this.show(await firstValueFrom(this.api.get(null, null)));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  /** Loads the team and month picked at the top. */
  protected async choose(): Promise<void> {
    this.cancel();
    try {
      this.show(
        await firstValueFrom(this.api.get(this.teamControl.value, this.monthControl.value)),
      );
    } catch (error) {
      this.error.set(problemMessage(error));
    }
  }

  protected startEditing(editing: Editing): void {
    this.error.set(null);
    this.editing.set(editing);
  }

  protected cancel(): void {
    this.error.set(null);
    this.editing.set(null);
  }

  protected setPodTarget({ pod, amount }: PodOverride): Promise<void> {
    const screen = this.screen();
    if (!screen) return Promise.resolve();
    return this.save(this.api.setPodOverride(pod.podId, screen.month, amount));
  }

  protected setTeamTarget(amount: number | null): Promise<void> {
    const screen = this.screen();
    if (!screen?.teamId) return Promise.resolve();
    return this.save(this.api.setTeamOverride(screen.teamId, screen.month, amount));
  }

  /** A settings change applies from the month shown. */
  protected changeSettings(multiples: TargetMultiples): Promise<void> {
    const screen = this.screen();
    if (!screen?.teamId) return Promise.resolve();
    return this.save(
      this.api.changeSettings(
        screen.teamId,
        screen.month,
        multiples.targetMultiple,
        multiples.buildingFrom,
        multiples.excellentFrom,
      ),
    );
  }

  private show(screen: Targets): void {
    this.screen.set(screen);
    this.teamControl.setValue(screen.teamId ?? '', { emitEvent: false });
    this.monthControl.setValue(screen.month, { emitEvent: false });
  }

  /** Every change answers with the whole screen, so the page shows exactly what was saved. */
  private async save(call: Observable<Targets>): Promise<void> {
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
