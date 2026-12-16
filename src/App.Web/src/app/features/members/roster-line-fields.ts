import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { startWith, switchMap } from 'rxjs';

import { positionOptions, ticksFor } from './member-format';
import { Position, RosterLineRequest, TeamOption } from './members.models';

/** The fields of one roster line. Native selects hold strings, so pay stays text until it is sent. */
export type RosterLineForm = FormGroup<{
  teamId: FormControl<string>;
  podId: FormControl<string>;
  position: FormControl<Position>;
  fixedPay: FormControl<string>;
  inPodPay: FormControl<boolean>;
  canCloseDeals: FormControl<boolean>;
}>;

export function rosterLineForm(start?: Partial<RosterLineRequest>): RosterLineForm {
  const position = start?.position ?? 'SalesExecutive';
  const form: RosterLineForm = new FormGroup({
    teamId: new FormControl(start?.teamId ?? '', { nonNullable: true }),
    podId: new FormControl(start?.podId ?? '', { nonNullable: true }),
    position: new FormControl<Position>(position, { nonNullable: true }),
    fixedPay: new FormControl(start?.fixedPay?.toString() ?? '', { nonNullable: true }),
    inPodPay: new FormControl(start?.inPodPay ?? ticksFor(position), { nonNullable: true }),
    canCloseDeals: new FormControl(start?.canCloseDeals ?? ticksFor(position), {
      nonNullable: true,
    }),
  });

  // A pod belongs to one team, so choosing another team clears the pod.
  form.controls.teamId.valueChanges.subscribe(() => form.controls.podId.setValue(''));

  // Choosing a position pre-fills the two ticks again; the person can still change them.
  form.controls.position.valueChanges.subscribe((value) => {
    form.controls.inPodPay.setValue(ticksFor(value));
    form.controls.canCloseDeals.setValue(ticksFor(value));
  });
  return form;
}

/** The request for the API. Pay goes as entered; the API checks it (0 or more, to the paisa). */
export function toLineRequest(form: RosterLineForm): RosterLineRequest {
  const value = form.getRawValue();
  const needsPod = value.position !== 'SeniorManager';
  return {
    teamId: value.teamId,
    podId: needsPod && value.podId ? value.podId : null,
    position: value.position,
    fixedPay: value.fixedPay.trim() === '' ? Number.NaN : Number(value.fixedPay),
    inPodPay: value.inPodPay,
    canCloseDeals: value.canCloseDeals,
  };
}

/** Team, pod, position, fixed pay and the two ticks (REQ-SETUP-003 roster line). */
@Component({
  selector: 'app-roster-line-fields',
  imports: [ReactiveFormsModule, HlmInputImports, HlmLabelImports, HlmNativeSelectImports],
  template: `
    <div class="grid gap-4 md:grid-cols-2" [formGroup]="form()">
      <div class="flex flex-col gap-1.5">
        <label hlmLabel [for]="idPrefix() + '-team'" class="text-text-secondary">Team</label>
        <hlm-native-select
          class="w-full"
          [selectId]="idPrefix() + '-team'"
          formControlName="teamId"
          selectClass="h-11 bg-surface text-body"
        >
          <option hlmNativeSelectOption value="">Choose a team</option>
          @for (team of teams(); track team.id) {
            <option hlmNativeSelectOption [value]="team.id">{{ team.name }}</option>
          }
        </hlm-native-select>
        @if (optionalTeam()) {
          <p class="text-sm text-text-muted">
            Leave empty for someone outside sales, like an Admin.
          </p>
        }
      </div>
      @if (inTeam()) {
        <div class="flex flex-col gap-1.5">
          <label hlmLabel [for]="idPrefix() + '-position'" class="text-text-secondary"
            >Position</label
          >
          <hlm-native-select
            class="w-full"
            [selectId]="idPrefix() + '-position'"
            formControlName="position"
            selectClass="h-11 bg-surface text-body"
          >
            @for (option of positions; track option.value) {
              <option hlmNativeSelectOption [value]="option.value">{{ option.label }}</option>
            }
          </hlm-native-select>
        </div>
        @if (needsPod()) {
          <div class="flex flex-col gap-1.5">
            <label hlmLabel [for]="idPrefix() + '-pod'" class="text-text-secondary">Pod</label>
            <hlm-native-select
              class="w-full"
              [selectId]="idPrefix() + '-pod'"
              formControlName="podId"
              selectClass="h-11 bg-surface text-body"
            >
              <option hlmNativeSelectOption value="">Choose a pod</option>
              @for (pod of pods(); track pod.id) {
                <option hlmNativeSelectOption [value]="pod.id">{{ pod.name }}</option>
              }
            </hlm-native-select>
          </div>
        } @else {
          <p class="self-end pb-2.5 text-sm text-text-muted">
            A Senior Manager sits over the whole team, with no pod.
          </p>
        }
        <div class="flex flex-col gap-1.5">
          <label hlmLabel [for]="idPrefix() + '-pay'" class="text-text-secondary"
            >Fixed pay (₹ a month)</label
          >
          <input
            hlmInput
            [id]="idPrefix() + '-pay'"
            formControlName="fixedPay"
            inputmode="decimal"
            placeholder="For example 25000"
            class="h-11 text-body"
          />
        </div>
        <label class="flex min-h-11 items-center gap-3 text-body">
          <input type="checkbox" formControlName="inPodPay" class="size-5 accent-primary" />
          In Pod Pay
        </label>
        <label class="flex min-h-11 items-center gap-3 text-body">
          <input type="checkbox" formControlName="canCloseDeals" class="size-5 accent-primary" />
          Can close deals
        </label>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RosterLineFields {
  readonly form = input.required<RosterLineForm>();
  readonly teams = input.required<TeamOption[]>();
  readonly idPrefix = input.required<string>();
  /** Team may be left empty: the member is then outside sales and gets no roster line (REQ-SETUP-003). */
  readonly optionalTeam = input(false);

  protected readonly positions = positionOptions;

  private readonly value = toSignal(
    toObservable(this.form).pipe(
      switchMap((form) => form.valueChanges.pipe(startWith(form.getRawValue()))),
    ),
  );

  /** Position, pod, pay and the ticks always show, except while an optional team is left empty. */
  protected readonly inTeam = computed(() => !this.optionalTeam() || !!this.value()?.teamId);

  protected readonly needsPod = computed(() => this.value()?.position !== 'SeniorManager');

  protected readonly pods = computed(
    () => this.teams().find((team) => team.id === this.value()?.teamId)?.pods ?? [],
  );
}
