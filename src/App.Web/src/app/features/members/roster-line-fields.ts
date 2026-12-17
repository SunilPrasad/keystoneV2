import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { startWith, switchMap } from 'rxjs';

import { RosterLineRequest, TeamOption } from './members.models';

/** The fields of one roster line. Native selects hold strings, so pay stays text until it is sent. */
export type RosterLineForm = FormGroup<{
  teamId: FormControl<string>;
  podId: FormControl<string>;
  fixedPay: FormControl<string>;
  inPodPay: FormControl<boolean>;
}>;

/**
 * REQ-SETUP-008 AC-6: the pod is optional for everyone. "In Pod Pay" starts off, means the same for everyone, and is
 * greyed out (and off) while no pod is picked.
 */
export function rosterLineForm(start?: Partial<RosterLineRequest>): RosterLineForm {
  const form: RosterLineForm = new FormGroup({
    teamId: new FormControl(start?.teamId ?? '', { nonNullable: true }),
    podId: new FormControl(start?.podId ?? '', { nonNullable: true }),
    fixedPay: new FormControl(start?.fixedPay?.toString() ?? '', { nonNullable: true }),
    inPodPay: new FormControl(
      { value: !!start?.podId && !!start?.inPodPay, disabled: !start?.podId },
      { nonNullable: true },
    ),
  });

  // A pod belongs to one team, so choosing another team clears the pod.
  form.controls.teamId.valueChanges.subscribe(() => form.controls.podId.setValue(''));

  form.controls.podId.valueChanges.subscribe((podId) => {
    const tick = form.controls.inPodPay;
    if (podId) {
      tick.enable({ emitEvent: false });
    } else {
      tick.setValue(false, { emitEvent: false });
      tick.disable({ emitEvent: false });
    }
  });
  return form;
}

/** The request for the API. Pay goes as entered; the API checks it (0 or more, to the paisa). */
export function toLineRequest(form: RosterLineForm): RosterLineRequest {
  const value = form.getRawValue();
  return {
    teamId: value.teamId,
    podId: value.podId || null,
    fixedPay: value.fixedPay.trim() === '' ? Number.NaN : Number(value.fixedPay),
    inPodPay: !!value.podId && value.inPodPay,
  };
}

/** Team, pod (optional), fixed pay and the "In Pod Pay" tick (REQ-SETUP-003 roster line, REQ-SETUP-008). */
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
          <label hlmLabel [for]="idPrefix() + '-pod'" class="text-text-secondary">Pod</label>
          <hlm-native-select
            class="w-full"
            [selectId]="idPrefix() + '-pod'"
            formControlName="podId"
            selectClass="h-11 bg-surface text-body"
          >
            <option hlmNativeSelectOption value="">No pod</option>
            @for (pod of pods(); track pod.id) {
              <option hlmNativeSelectOption [value]="pod.id">{{ pod.name }}</option>
            }
          </hlm-native-select>
        </div>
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
        <div class="flex flex-col gap-1.5">
          <!-- Desktop: a label-high space, so the tick box lines up with the pay box beside it. -->
          <span class="hidden text-sm leading-none md:block" aria-hidden="true">&nbsp;</span>
          <label
            class="flex h-11 items-center gap-3 text-body"
            [class.text-text-muted]="!value()?.podId"
          >
            <input type="checkbox" formControlName="inPodPay" class="size-5 accent-primary" />
            In Pod Pay
          </label>
          @if (!value()?.podId) {
            <p class="text-sm text-text-muted">Only someone in a pod counts toward Pod Pay.</p>
          }
        </div>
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

  protected readonly value = toSignal(
    toObservable(this.form).pipe(
      switchMap((form) => form.valueChanges.pipe(startWith(form.getRawValue()))),
    ),
  );

  /** Pod, pay and the tick always show, except while an optional team is left empty. */
  protected readonly inTeam = computed(() => !this.optionalTeam() || !!this.value()?.teamId);

  protected readonly pods = computed(
    () => this.teams().find((team) => team.id === this.value()?.teamId)?.pods ?? [],
  );
}
