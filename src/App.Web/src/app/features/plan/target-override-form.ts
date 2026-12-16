import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';

import { ErrorAlert } from '../../shared/ui/error-alert';

/**
 * REQ-PLAN-001 AC-3/AC-4: sets one month's target in rupees, for a pod or the team.
 * Emits the amount, or null to go back to the calculated target.
 */
@Component({
  selector: 'app-target-override-form',
  imports: [ReactiveFormsModule, HlmButtonImports, HlmInputImports, HlmLabelImports, ErrorAlert],
  templateUrl: './target-override-form.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TargetOverrideForm implements OnInit {
  /** For example "Pod A target for December 2026". */
  readonly label = input.required<string>();
  /** The override already set, if any. */
  readonly current = input<number | null>(null);
  readonly busy = input(false);
  /** The API's answer to the last save. */
  readonly error = input<string | null>(null);

  readonly saved = output<number | null>();
  readonly cancelled = output<void>();

  protected readonly amount = new FormControl('', { nonNullable: true });
  private readonly typingError = signal<string | null>(null);
  protected readonly shownError = computed(() => this.typingError() ?? this.error());

  ngOnInit(): void {
    const current = this.current();
    this.amount.setValue(current === null ? '' : String(current));
  }

  /** An empty box clears the override. */
  protected save(): void {
    const text = this.amount.value.trim();
    const amount = text === '' ? null : Number(text);
    if (amount !== null && !Number.isFinite(amount)) {
      this.typingError.set('Enter a target of ₹0 or more, to the paisa.');
      return;
    }
    this.typingError.set(null);
    this.saved.emit(amount);
  }

  protected clear(): void {
    this.typingError.set(null);
    this.saved.emit(null);
  }
}
