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
import { changeMeta, changeText, changeTitle, longDate, money } from './member-format';
import { MembersApi } from './members.api';
import {
  DesignationOption,
  MemberAccess,
  MemberDetail,
  MemberWeeklyOffChoice,
  RosterLine,
  TeamOption,
  toSignIn,
} from './members.models';
import { Session } from '../../core/session';
import { MemberRoles } from '../roles/member-roles';
import { DesignationField } from './designation-field';
import { MemberSignInCard } from './member-sign-in-card';
import { RosterLineFields, rosterLineForm, toLineRequest } from './roster-line-fields';

type Mode = 'view' | 'edit' | 'change' | 'weeklyOff';

/**
 * REQ-SETUP-003/003b: one member's current details, the changes planned for coming months, and the history.
 * Nothing changes in a past month: changes start this month or later. Removing from a pod or the company is
 * done from the members list.
 */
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
    DesignationField,
    MemberRoles,
    MemberSignInCard,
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

  /** REQ-SETUP-004: only Admins see and change a member's roles. */
  protected readonly canManageRoles = inject(Session).can('roles.manage');

  protected readonly member = signal<MemberDetail | null>(null);
  protected readonly teams = signal<TeamOption[]>([]);
  protected readonly designations = signal<DesignationOption[]>([]);
  protected readonly loadError = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly mode = signal<Mode>('view');

  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly email = new FormControl('', { nonNullable: true });
  protected readonly designation = new FormControl('', { nonNullable: true });
  protected readonly fromMonth = new FormControl('', { nonNullable: true });
  protected readonly weeklyOffValue = new FormControl('', { nonNullable: true });
  protected readonly weeklyOffFrom = new FormControl('', { nonNullable: true });
  protected line = rosterLineForm();

  protected readonly money = money;
  protected readonly longDate = longDate;
  protected readonly monthLabel = monthLabel;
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

  /** Lines that start in a coming month: changes already planned. */
  protected readonly planned = computed<RosterLine[]>(() => {
    const member = this.member();
    if (!member) return [];
    return member.history
      .filter((line) => line.fromMonth > member.currentMonth)
      .sort((a, b) => a.fromMonth.localeCompare(b.fromMonth));
  });

  /** The month after this one: when a removal takes effect. */
  protected readonly nextMonth = computed(
    () => upcomingMonths(this.member()?.currentMonth ?? '2000-01', 2)[1],
  );

  /** In a pod after this month. */
  protected readonly inPodLater = computed(() => {
    const member = this.member();
    if (!member) return false;
    const next = this.nextMonth().value;
    return member.history.some((line) => line.untilMonth === null || line.untilMonth >= next);
  });

  /** This month's place ends with this month and nothing follows: they're out of the pod from next month. */
  protected readonly leavingPod = computed(() => {
    const current = this.current();
    return !!current && current.untilMonth === this.member()?.currentMonth && !this.inPodLater();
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

  /** "When does this start?": this month or a later one, never a past month. */
  protected readonly startMonths = computed<Option<string>[]>(() => {
    const options = upcomingMonths(this.member()?.currentMonth ?? '2000-01');
    return options.map((option, index) => ({
      value: option.value,
      label:
        index === 0
          ? `This month (${option.label})`
          : index === 1
            ? `Next month (${option.label})`
            : option.label,
    }));
  });

  /** One line in the history, for example "Rentals · Pod A". */
  protected placeText(line: RosterLine): string {
    return `${line.teamName}${line.podName ? ' · ' + line.podName : ''}`;
  }

  /** The sentence above Save, for example "From January 2027, Rahul will be in Pod A on ₹55,000. December 2026 stays as it is." */
  protected changeSummary(): string {
    const member = this.member();
    const value = this.line.getRawValue();
    const month = this.fromMonth.value;
    if (!member || !month || !value.teamId) return '';
    const team = this.teams().find((option) => option.id === value.teamId);
    const pod = team?.pods.find((option) => option.id === value.podId);
    const where = pod ? pod.name : team ? `${team.name}, in no pod` : undefined;
    const pay = Number(value.fixedPay);
    const payText = value.fixedPay !== '' && Number.isFinite(pay) ? ` on ${money(pay)}` : '';
    const sentence = `From ${monthLabel(month)}, ${member.name} will be in ${where ?? 'the team'}${payText}.`;
    return month > member.currentMonth
      ? `${sentence} ${monthLabel(member.currentMonth)} stays as it is.`
      : sentence;
  }

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    try {
      const [member, list] = await Promise.all([
        firstValueFrom(this.api.get(id)),
        firstValueFrom(this.api.list()),
      ]);
      this.member.set(member);
      this.teams.set(list.teams);
      this.designations.set(list.designations);
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  /** REQ-SETUP-005: the sign-in card changed this member's access. */
  protected accessChanged(access: MemberAccess): void {
    const member = this.member();
    if (member) {
      this.member.set({ ...member, signIn: toSignIn(access) });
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
      this.designation.setValue(member.designationId ?? '');
    } else if (mode === 'change') {
      const current = this.current();
      this.fromMonth.setValue(member.currentMonth);
      this.line = rosterLineForm(
        current ? { ...current, fixedPay: current.fixedPay ?? undefined } : undefined,
      );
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
        return this.run(
          this.api.update(
            member.id,
            this.name.value,
            this.email.value,
            this.designation.value || null,
          ),
        );
      case 'change':
        return this.run(
          this.api.changeFrom(member.id, this.fromMonth.value, toLineRequest(this.line)),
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
