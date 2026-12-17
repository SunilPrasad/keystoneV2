import { ChangeDetectionStrategy, Component, input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideEye, lucideEyeOff } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';

/** A password box with Show and Hide, and an optional hint under it (REQ-PLAT-003, REQ-SETUP-005, REQ-SETUP-006). */
@Component({
  selector: 'app-password-field',
  imports: [ReactiveFormsModule, NgIcon, HlmButtonImports, HlmInputImports, HlmLabelImports],
  providers: [provideIcons({ lucideEye, lucideEyeOff })],
  template: `
    <div class="flex flex-col gap-1.5">
      <label hlmLabel [for]="inputId()" class="text-text-secondary">{{ label() }}</label>
      <div class="relative">
        <input
          hlmInput
          [id]="inputId()"
          [type]="shown() ? 'text' : 'password'"
          [formControl]="control()"
          [attr.autocomplete]="autocomplete()"
          class="h-12 pr-12 text-body"
        />
        <button
          type="button"
          hlmBtn
          variant="ghost"
          size="icon"
          class="absolute top-1.5 right-1.5 text-text-muted"
          [attr.aria-label]="shown() ? 'Hide password' : 'Show password'"
          [attr.aria-pressed]="shown()"
          (click)="shown.set(!shown())"
        >
          <ng-icon [name]="shown() ? 'lucideEyeOff' : 'lucideEye'" size="18" aria-hidden="true" />
        </button>
      </div>
      @if (hint(); as text) {
        <p class="text-sm text-text-muted">{{ text }}</p>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PasswordField {
  readonly control = input.required<FormControl<string>>();
  readonly inputId = input.required<string>();
  readonly label = input('Password');
  readonly autocomplete = input<'current-password' | 'new-password'>('new-password');
  readonly hint = input<string | null>(null);

  protected readonly shown = signal(false);
}
