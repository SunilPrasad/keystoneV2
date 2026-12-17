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
import { ConfirmDialog } from '../../shared/ui/confirm-dialog';
import { PageHeader } from '../../shared/ui/page-header';
import { DesignationField } from './designation-field';
import { MemberSignInSummary } from './member-sign-in-summary';
import { invitationSentText } from './sign-in-format';
import { SuccessAlert } from '../../shared/ui/success-alert';
import { money } from './member-format';
import { MembersApi } from './members.api';
import { MemberRow, Members, toSignIn } from './members.models';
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
    ConfirmDialog,
    PageHeader,
    RosterLineFields,
    DesignationField,
    MemberSignInSummary,
    SuccessAlert,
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
    designationId: new FormControl('', { nonNullable: true }),
  });
  protected readonly line = rosterLineForm();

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

  // ---- Remove from pod or company: tick members, choose the action, confirm ----

  /** The ticked members. Only members the viewer manages, and never themselves, can be ticked. */
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  protected readonly removing = signal<'pod' | 'company' | null>(null);
  protected readonly removeResult = signal<string | null>(null);
  protected readonly removeErrors = signal<string[]>([]);
  /** The member being invited from the list, if any. */
  protected readonly inviting = signal<string | null>(null);

  protected canSelect(member: MemberRow): boolean {
    return member.canManage && !member.isMe;
  }

  protected readonly selectable = computed(() =>
    this.visibleMembers().filter((member) => this.canSelect(member)),
  );

  /** Ticked members still in the list, in list order. */
  protected readonly chosen = computed(() =>
    this.visibleMembers().filter((member) => this.selected().has(member.id)),
  );

  protected readonly allChosen = computed(
    () => this.selectable().length > 0 && this.chosen().length === this.selectable().length,
  );

  protected toggle(member: MemberRow): void {
    const next = new Set(this.selected());
    if (next.has(member.id)) next.delete(member.id);
    else next.add(member.id);
    this.selected.set(next);
  }

  protected toggleAll(): void {
    this.selected.set(
      this.allChosen() ? new Set() : new Set(this.selectable().map((member) => member.id)),
    );
  }

  private readonly nextMonth = computed(
    () => upcomingMonths(this.screen()?.currentMonth ?? '2000-01', 2)[1].label,
  );

  protected readonly confirmTitle = computed(() => {
    const count = this.chosen().length;
    const who = count === 1 ? this.chosen()[0].name : `${count} members`;
    return this.removing() === 'pod'
      ? `Remove ${who} from their pod?`
      : `Remove ${who} from the company?`;
  });

  /** Says what happens: nobody leaves mid-month, so this month still counts them. */
  protected readonly confirmText = computed(() => {
    const names = this.chosen().map((member) => member.name);
    const who =
      names.length <= 1 ? (names[0] ?? '') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
    const month = monthLabel(this.screen()?.currentMonth ?? '2000-01');
    return this.removing() === 'pod'
      ? `${who} will stay in the company and be in no pod from ${this.nextMonth()}. ${month} still counts them, and changes planned for later months are dropped.`
      : `${who} will be removed from the company from ${this.nextMonth()} and leave this list now. ${month} still counts them.`;
  });

  protected askRemove(kind: 'pod' | 'company'): void {
    this.removeResult.set(null);
    this.removeErrors.set([]);
    this.removing.set(kind);
  }

  protected cancelRemove(): void {
    if (!this.busy()) this.removing.set(null);
  }

  /** REQ-SETUP-005: invite from the list; the row shows the new status. */
  protected async invite(member: MemberRow): Promise<void> {
    this.inviting.set(member.id);
    this.removeResult.set(null);
    this.removeErrors.set([]);
    try {
      const access = await firstValueFrom(this.api.invite(member.id));
      this.screen.update((screen) =>
        screen === null
          ? screen
          : {
              ...screen,
              members: screen.members.map((row) =>
                row.id === member.id ? { ...row, signIn: toSignIn(access) } : row,
              ),
            },
      );
      this.removeResult.set(invitationSentText(member.name, member.email, access));
    } catch (error) {
      this.removeErrors.set([problemMessage(error)]);
    } finally {
      this.inviting.set(null);
    }
  }

  protected async confirmRemove(): Promise<void> {
    const kind = this.removing();
    const members = this.chosen();
    if (!kind || members.length === 0) return;
    this.busy.set(true);
    const errors: string[] = [];
    let done = 0;
    for (const member of members) {
      try {
        await firstValueFrom(
          kind === 'pod'
            ? this.api.removeFromPod(member.id)
            : this.api.removeFromCompany(member.id),
        );
        done++;
      } catch (error) {
        errors.push(`${member.name}: ${problemMessage(error)}`);
      }
    }
    try {
      this.screen.set(await firstValueFrom(this.api.list()));
    } catch (error) {
      errors.push(problemMessage(error));
    }
    this.selected.set(new Set());
    this.busy.set(false);
    this.removing.set(null);
    if (done > 0) {
      const who = done === 1 ? '1 member' : `${done} members`;
      this.removeResult.set(
        kind === 'pod'
          ? `Removed ${who} from their pod from ${this.nextMonth()}.`
          : `Removed ${who} from the company from ${this.nextMonth()}.`,
      );
    }
    this.removeErrors.set(errors);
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
          designationId: person.designationId || null,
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
