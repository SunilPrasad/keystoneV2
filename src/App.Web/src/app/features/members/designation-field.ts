import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';

import { DesignationOption } from './members.models';

/**
 * REQ-SETUP-008 AC-3: a person's designation, picked from the company's own list. A label only. Empty means none.
 * The control holds the designation id, or '' for none.
 */
@Component({
  selector: 'app-designation-field',
  imports: [ReactiveFormsModule, HlmLabelImports, HlmNativeSelectImports],
  template: `
    <div class="flex flex-col gap-1.5">
      <label hlmLabel [for]="selectId()" class="text-text-secondary">Designation</label>
      <hlm-native-select
        class="w-full"
        [selectId]="selectId()"
        [formControl]="control()"
        selectClass="h-11 bg-surface text-body"
      >
        <option hlmNativeSelectOption value="">No designation</option>
        @for (designation of designations(); track designation.id) {
          <option hlmNativeSelectOption [value]="designation.id">{{ designation.name }}</option>
        }
      </hlm-native-select>
      @if (designations().length === 0) {
        <p class="text-sm text-text-muted">An Admin adds designations in Team setup.</p>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DesignationField {
  readonly control = input.required<FormControl<string>>();
  readonly designations = input.required<DesignationOption[]>();
  readonly selectId = input.required<string>();
}
