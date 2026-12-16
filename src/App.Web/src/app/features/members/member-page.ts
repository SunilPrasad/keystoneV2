import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgTemplateOutlet } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideArrowLeft,
  lucideCalendarDays,
  lucideCircleAlert,
  lucideInfo,
  lucideTriangleAlert,
} from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { DayOfWeek, Option, monthLabel, upcomingMonths, weekDays } from '../../shared/calendar';
import { PageHeader } from '../../shared/ui/page-header';
import {
  changeMeta,
  changeText,
  changeTitle,
  lastDayOf,
  longDate,
  money,
  months,
  positionLabels,
} from './member-format';
import { MembersApi } from './members.api';
import { MemberDetail, MemberWeeklyOffChoice, RosterLine, TeamOption } from './members.models';
import { RosterLineFields, rosterLineForm, toLineRequest } from './roster-line-fields';

type Mode = 'view' | 'edit' | 'change' | 'leave' | 'weeklyOff';

/** REQ-SETUP-003: one member, their roster history and the changes from a month. */
@Component({
  selector: 'app-member-page',
  imports: [
    NgTemplateOutlet,
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    HlmAlertImports,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    HlmNativeSelectImports,
    PageHeader,
    RosterLineFields,
  ],
  providers: [
    provideIcons({
      lucideArrowLeft,
      lucideCalendarDays,
      lucideCircleAlert,
      lucideInfo,
      lucideTriangleAlert,
    }),
  ],
  templateUrl: './member-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemberPage implements OnInit {
  private readonly api = inject(MembersApi);
  private readonly route = inject(ActivatedRoute);

  protected readonly member = signal<MemberDetail | null>(null);
  protected readonly teams = signal<TeamOption[]>([]);
  protected readonly loadError = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly mode = signal<Mode>('view');

  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly email = new FormControl('', { nonNullable: true });
  protected readonly fromMonth = new FormControl('', { nonNullable: true });
  protected readonly leftMonth = new FormControl('', { nonNullable: true });
  protected readonly weeklyOffValue = new FormControl('', { nonNullable: true });
  protected readonly weeklyOffFrom = new FormControl('', { nonNullable: true });
  protected line = rosterLineForm();

  protected readonly positionLabels = positionLabels;
  protected readonly money = money;
  protected readonly months = months;
  protected readonly longDate = longDate;
  protected readonly monthLabel = monthLabel;
  protected readonly lastDayOf = lastDayOf;
  protected readonly changeTitle = changeTitle;
  protected readonly changeText = changeText;
  protected readonly changeMeta = changeMeta;

  /** The line that covers this month, if any. */
  protected readonly current = computed<RosterLine | null>(() => {
    const member = this.member();
    if (!member) return null;
    const month = member.currentMonth;
    return (
      member.history.find(
        (line) => line.fromMonth <= month && (line.untilMonth === null || line.untilMonth >= month),
      ) ?? null
    );
  });

  /** AC-2: the API refuses changes to your own line; the screen says so up front. */
  protected readonly canChangeLine = computed(() => {
    const member = this.member();
    return !!member && member.canManage && !member.isMe;
  });

  protected readonly weeklyOffChoices = computed<Option<string>[]>(() => [
    { value: '', label: 'Team default' },
    ...weekDays.map((day) => ({ value: day, label: day })),
    { value: 'None', label: 'No weekly off day' },
  ]);

  protected readonly weeklyOffMonths = computed(() =>
    upcomingMonths(this.member()?.currentMonth ?? '2000-01'),
  );

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    try {
      const [member, list] = await Promise.all([
        firstValueFrom(this.api.get(id)),
        firstValueFrom(this.api.list()),
      ]);
      this.member.set(member);
      this.teams.set(list.teams);
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  protected is(mode: Mode): boolean {
    return this.mode() === mode;
  }

  protected start(mode: Mode): void {
    const member = this.member();
    if (!member) return;
    this.error.set(null);
    if (mode === 'edit') {
      this.name.setValue(member.name);
      this.email.setValue(member.email);
    } else if (mode === 'change') {
      const current = this.current();
      this.fromMonth.setValue(member.currentMonth);
      this.line = rosterLineForm(
        current
          ? { ...current, fixedPay: current.fixedPay ?? undefined }
          : { position: 'SalesExecutive' },
      );
    } else if (mode === 'leave') {
      this.leftMonth.setValue(member.currentMonth);
    } else if (mode === 'weeklyOff') {
      this.weeklyOffValue.setValue(
        member.weeklyOffChoice === 'Day'
          ? (member.weeklyOffDay ?? '')
          : member.weeklyOffChoice === 'None'
            ? 'None'
            : '',
      );
      this.weeklyOffFrom.setValue(member.currentMonth);
    }
    this.mode.set(mode);
  }

  protected cancel(): void {
    this.error.set(null);
    this.mode.set('view');
  }

  protected weeklyOffText(choice: MemberWeeklyOffChoice, day: DayOfWeek | null): string {
    if (choice === 'None') return 'No weekly off day';
    if (choice === 'TeamDefault') return day ? `Team default (${day})` : 'Team default (none)';
    return day ?? '';
  }

  protected save(): Promise<void> {
    const member = this.member();
    if (!member) return Promise.resolve();
    switch (this.mode()) {
      case 'edit':
        return this.run(this.api.update(member.id, this.name.value, this.email.value));
      case 'change':
        return this.run(
          this.api.changeFrom(member.id, this.fromMonth.value, toLineRequest(this.line)),
        );
      case 'leave':
        return this.run(
          this.api.leave(member.id, this.leftMonth.value ? lastDayOf(this.leftMonth.value) : ''),
        );
      case 'weeklyOff': {
        const value = this.weeklyOffValue.value;
        const choice: MemberWeeklyOffChoice =
          value === '' ? 'TeamDefault' : value === 'None' ? 'None' : 'Day';
        const day = choice === 'Day' ? (value as DayOfWeek) : null;
        return this.run(this.api.changeWeeklyOff(member.id, choice, day, this.weeklyOffFrom.value));
      }
      default:
        return Promise.resolve();
    }
  }

  private async run(call: Observable<MemberDetail>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.member.set(await firstValueFrom(call));
      this.mode.set('view');
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
