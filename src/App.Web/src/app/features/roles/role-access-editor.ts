import { ChangeDetectionStrategy, Component, OnInit, computed, input, output } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideTriangleAlert } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';

import { PermissionScope } from '../../core/session';
import { Access, Role, RoleRequest } from './roles.models';
import { byArea, scopeOptions, sensitiveWarning } from './roles.format';

type AccessRow = FormGroup<{ on: FormControl<boolean>; scope: FormControl<PermissionScope> }>;

/**
 * The accesses of one role (REQ-SETUP-004 AC-3): a tick per access, grouped by area, and whose data it covers where
 * that can be chosen. A newly ticked access starts at Own, the narrowest scope.
 */
@Component({
  selector: 'app-role-access-editor',
  imports: [ReactiveFormsModule, NgIcon, HlmButtonImports, HlmNativeSelectImports],
  providers: [provideIcons({ lucideTriangleAlert })],
  template: `
    <form class="flex flex-col gap-5" (submit)="$event.preventDefault(); submit()">
      @for (group of groups(); track group.area) {
        <fieldset class="flex flex-col gap-1">
          <legend class="mb-1 text-sm font-semibold text-text-muted">{{ group.area }}</legend>
          @for (access of group.accesses; track access.code) {
            @let row = rowFor(access);
            <div
              class="flex flex-col gap-2 py-1 md:flex-row md:items-center md:justify-between"
              [formGroup]="row"
            >
              <label class="flex min-h-11 items-center gap-3 text-body">
                <input type="checkbox" formControlName="on" class="size-5 accent-primary" />
                {{ access.name }}
              </label>
              @if (isOn(access)) {
                @if (access.isCompanyOnly) {
                  <span class="text-sm text-text-muted md:pr-1">Whole company</span>
                } @else {
                  <hlm-native-select
                    class="w-full md:w-56"
                    [selectId]="idPrefix() + '-' + access.code"
                    formControlName="scope"
                    selectClass="h-11 bg-surface text-body"
                    [attr.aria-label]="'Whose data for ' + access.name"
                  >
                    @for (option of scopes; track option.value) {
                      <option hlmNativeSelectOption [value]="option.value">
                        {{ option.label }}
                      </option>
                    }
                  </hlm-native-select>
                }
              }
            </div>
            @if (access.isSensitive && isOn(access)) {
              <p class="flex items-center gap-2 text-sm font-medium text-danger">
                <ng-icon name="lucideTriangleAlert" size="16" aria-hidden="true" />
                {{ warning(access) }}
              </p>
            }
          }
        </fieldset>
      }
      <div class="flex gap-2">
        <button
          hlmBtn
          type="submit"
          class="h-11 flex-1 px-5 text-body md:flex-none"
          [disabled]="busy()"
        >
          Save accesses
        </button>
        <button
          hlmBtn
          variant="outline"
          type="button"
          class="h-11 flex-1 px-5 text-body md:flex-none"
          (click)="cancelled.emit()"
        >
          Cancel
        </button>
      </div>
    </form>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RoleAccessEditor implements OnInit {
  readonly role = input.required<Role>();
  readonly accesses = input.required<Access[]>();
  readonly idPrefix = input.required<string>();
  readonly busy = input(false);

  readonly saved = output<RoleRequest['accesses']>();
  readonly cancelled = output();

  protected readonly scopes = scopeOptions;
  protected readonly warning = sensitiveWarning;
  protected readonly groups = computed(() => byArea(this.accesses()));

  private readonly rows = new FormArray<AccessRow>([]);
  private readonly value = toSignal(this.rows.valueChanges, { initialValue: [] });

  ngOnInit(): void {
    for (const access of this.accesses()) {
      const granted = this.role().accesses.find((row) => row.code === access.code);
      this.rows.push(
        new FormGroup({
          on: new FormControl(granted !== undefined, { nonNullable: true }),
          scope: new FormControl<PermissionScope>(granted?.scope ?? 'Own', { nonNullable: true }),
        }),
      );
    }

    this.rows.updateValueAndValidity();
  }

  protected rowFor(access: Access): AccessRow {
    return this.rows.at(this.indexOf(access));
  }

  protected isOn(access: Access): boolean {
    this.value();
    return this.rowFor(access).controls.on.value;
  }

  protected submit(): void {
    this.saved.emit(
      this.accesses()
        .filter((access) => this.isOn(access))
        .map((access) => ({
          code: access.code,
          scope: access.isCompanyOnly ? null : this.rowFor(access).controls.scope.value,
        })),
    );
  }

  private indexOf(access: Access): number {
    return this.accesses().indexOf(access);
  }
}
