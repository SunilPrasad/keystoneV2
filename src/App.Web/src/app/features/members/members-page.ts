import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideCircleAlert,
  lucideTriangleAlert,
  lucideUserPlus,
  lucideUsers,
} from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { firstValueFrom, startWith } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { Option, monthLabel, upcomingMonths } from '../../shared/calendar';
import { PageHeader } from '../../shared/ui/page-header';
import { money, positionLabels } from './member-format';
import { MembersApi } from './members.api';
import { MemberRow, Members } from './members.models';
import { RosterLineFields, rosterLineForm, toLineRequest } from './roster-line-fields';

/** REQ-SETUP-003: Team setup › Members. What each member sees follows their permissions; the API decides. */
@Component({
  selector: 'app-members-page',
  imports: [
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
    provideIcons({ lucideCircleAlert, lucideTriangleAlert, lucideUserPlus, lucideUsers }),
  ],
  templateUrl: './members-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MembersPage implements OnInit {
  private readonly api = inject(MembersApi);
  private readonly router = inject(Router);

  protected readonly screen = signal<Members | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly adding = signal(false);
  protected readonly addError = signal<string | null>(null);
  protected readonly busy = signal(false);

  protected readonly person = new FormGroup({
    name: new FormControl('', { nonNullable: true }),
    email: new FormControl('', { nonNullable: true }),
    startMonth: new FormControl('', { nonNullable: true }),
  });
  protected readonly line = rosterLineForm();

  protected readonly positionLabels = positionLabels;
  protected readonly money = money;

  /** Members join this month; their pod place starts this month or a later one, never a past month. */
  protected readonly startMonths = computed<Option<string>[]>(() =>
    upcomingMonths(this.screen()?.currentMonth ?? '2000-01').map((option, index) => ({
      value: option.value,
      label: index === 0 ? `This month (${option.label})` : option.label,
    })),
  );

  /** The pay column shows only when the API sent pay for someone (AC-1). */
  protected readonly showPay = computed(
    () => this.screen()?.members.some((member) => member.fixedPay !== null) ?? false,
  );

  /** Which team the list shows ("all" for every team), and whether to keep only members in a pod. */
  protected readonly teamFilter = new FormControl('all', { nonNullable: true });
  protected readonly podOnly = new FormControl(false, { nonNullable: true });
  private readonly team = toSignal(this.teamFilter.valueChanges.pipe(startWith('all')), {
    initialValue: 'all',
  });
  private readonly onlyInPod = toSignal(this.podOnly.valueChanges.pipe(startWith(false)), {
    initialValue: false,
  });

  /** Every team the viewer can see members or pods of, by name. */
  protected readonly teamChoices = computed(() => {
    const screen = this.screen();
    const teams = new Map<string, string>();
    for (const pod of screen?.pods ?? []) teams.set(pod.teamId, pod.teamName);
    for (const member of screen?.members ?? []) {
      if (member.teamId && member.teamName) teams.set(member.teamId, member.teamName);
    }
    return [...teams]
      .map(([id, name]) => ({ id, name }))
      .sort((a, b) => a.name.localeCompare(b.name));
  });

  protected readonly visibleMembers = computed(() =>
    (this.screen()?.members ?? []).filter(
      (member) =>
        (this.team() === 'all' || member.teamId === this.team()) &&
        (!this.onlyInPod() || member.podId !== null),
    ),
  );

  protected readonly visiblePods = computed(() =>
    (this.screen()?.pods ?? []).filter(
      (pod) => this.team() === 'all' || pod.teamId === this.team(),
    ),
  );

  /** The pod column: just the pod, with the team only when all teams are shown. */
  protected podText(member: MemberRow): string {
    if (!member.teamName) return '—';
    if (this.team() !== 'all') return member.podName ?? '—';
    return member.podName ? `${member.teamName} · ${member.podName}` : member.teamName;
  }

  protected yesNo(value: boolean | null): string {
    return value === null ? '—' : value ? 'Yes' : 'No';
  }
  protected readonly monthLabel = monthLabel;

  async ngOnInit(): Promise<void> {
    try {
      const screen = await firstValueFrom(this.api.list());
      this.screen.set(screen);
      this.person.controls.startMonth.setValue(screen.currentMonth);
      const first = this.teamChoices()[0];
      if (first) this.teamFilter.setValue(first.id);
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  protected startAdding(): void {
    this.addError.set(null);
    this.adding.set(true);
  }

  protected async add(): Promise<void> {
    const person = this.person.getRawValue();
    this.busy.set(true);
    this.addError.set(null);
    try {
      const added = await firstValueFrom(
        this.api.add({
          name: person.name,
          email: person.email,
          firstLine: this.line.controls.teamId.value ? toLineRequest(this.line) : null,
          startMonth: this.line.controls.teamId.value ? person.startMonth : null,
        }),
      );
      await this.router.navigate(['/team-setup/members', added.id]);
    } catch (error) {
      this.addError.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
