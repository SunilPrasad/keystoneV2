import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideCalendarDays,
  lucideCircleAlert,
  lucidePencil,
  lucidePlus,
  lucideTrash2,
} from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { DayOfWeek, monthLabel, upcomingMonths } from '../../shared/calendar';
import { positionLabels } from '../members/member-format';
import { TeamsApi } from './teams.api';
import { Pod, Team, Teams } from './teams.models';
import { choiceValue, describe, toRequest, weeklyOffChoices } from './team-weekly-off';

/** What the card is doing right now; only one thing at a time keeps a phone screen simple. */
type Mode =
  | { kind: 'view' }
  | { kind: 'renameTeam' }
  | { kind: 'removeTeam' }
  | { kind: 'weeklyOff' }
  | { kind: 'renamePod'; podId: string }
  | { kind: 'removePod'; podId: string };

/** One team on Team setup › Teams (REQ-SETUP-002): its weekly off day and its pods. */
@Component({
  selector: 'app-team-card',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    HlmAlertImports,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    HlmNativeSelectImports,
  ],
  providers: [
    provideIcons({ lucideCalendarDays, lucideCircleAlert, lucidePencil, lucidePlus, lucideTrash2 }),
  ],
  templateUrl: './team-card.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamCard {
  private readonly api = inject(TeamsApi);

  protected readonly positionLabels = positionLabels;

  readonly team = input.required<Team>();
  readonly companyWeeklyOffDay = input<DayOfWeek | null>(null);
  readonly currentMonth = input.required<string>();
  /** The whole Teams screen as the API returned it after a change. */
  readonly changed = output<Teams>();

  protected readonly mode = signal<Mode>({ kind: 'view' });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly teamName = new FormControl('', { nonNullable: true });
  protected readonly podName = new FormControl('', { nonNullable: true });
  protected readonly newPod = new FormControl('', { nonNullable: true });
  protected readonly weeklyOffValue = new FormControl('', { nonNullable: true });
  protected readonly weeklyOffFrom = new FormControl('', { nonNullable: true });

  protected readonly choices = computed(() => weeklyOffChoices(this.companyWeeklyOffDay()));
  protected readonly fromMonths = computed(() => upcomingMonths(this.currentMonth()));
  protected readonly weeklyOffNow = computed(() =>
    describe(
      { choice: this.team().weeklyOffChoice, day: this.team().weeklyOffDay },
      this.companyWeeklyOffDay(),
    ),
  );
  protected readonly monthLabel = monthLabel;
  protected readonly describe = describe;

  protected is(kind: Mode['kind'], podId?: string): boolean {
    const mode = this.mode();
    return mode.kind === kind && (podId === undefined || ('podId' in mode && mode.podId === podId));
  }

  protected start(mode: Mode, pod?: Pod): void {
    this.error.set(null);
    if (mode.kind === 'renameTeam') {
      this.teamName.setValue(this.team().name);
    } else if (mode.kind === 'renamePod' && pod) {
      this.podName.setValue(pod.name);
    } else if (mode.kind === 'weeklyOff') {
      this.weeklyOffValue.setValue(
        choiceValue({ choice: this.team().weeklyOffChoice, day: this.team().weeklyOffDay }),
      );
      this.weeklyOffFrom.setValue(this.currentMonth());
    }

    this.mode.set(mode);
  }

  protected cancel(): void {
    this.error.set(null);
    this.mode.set({ kind: 'view' });
  }

  protected renameTeam(): Promise<void> {
    return this.run(this.api.renameTeam(this.team().id, this.teamName.value));
  }

  protected removeTeam(): Promise<void> {
    return this.run(this.api.removeTeam(this.team().id));
  }

  protected saveWeeklyOff(): Promise<void> {
    return this.run(
      this.api.changeWeeklyOff(
        this.team().id,
        toRequest(this.weeklyOffValue.value, this.weeklyOffFrom.value),
      ),
    );
  }

  protected renamePod(podId: string): Promise<void> {
    return this.run(this.api.renamePod(this.team().id, podId, this.podName.value));
  }

  protected removePod(podId: string): Promise<void> {
    return this.run(this.api.removePod(this.team().id, podId));
  }

  protected async addPod(): Promise<void> {
    await this.run(this.api.addPod(this.team().id, this.newPod.value));
    if (!this.error()) {
      this.newPod.setValue('');
    }
  }

  /** Sends one change; on success the page shows the returned screen, on failure the API's own words. */
  private async run(request: Observable<Teams>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const teams = await firstValueFrom(request);
      this.mode.set({ kind: 'view' });
      this.changed.emit(teams);
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
