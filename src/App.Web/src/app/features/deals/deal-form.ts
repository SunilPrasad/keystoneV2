import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';

import { ErrorAlert } from '../../shared/ui/error-alert';
import { Deal, DealFormOptions, DealRequest, DealType, personText } from './deals.models';

/**
 * REQ-DEAL-001: log a deal, or change one from this month. The share is filled in from the type and can be changed;
 * the API works out the net brokerage and the pod from whose deal it is.
 */
@Component({
  selector: 'app-deal-form',
  imports: [
    ReactiveFormsModule,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    HlmNativeSelectImports,
    ErrorAlert,
  ],
  templateUrl: './deal-form.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DealForm implements OnInit {
  readonly options = input.required<DealFormOptions>();
  /** The deal being changed, or null to log a new one. */
  readonly deal = input<Deal | null>(null);
  readonly busy = input(false);
  /** The API's answer to the last save. */
  readonly error = input<string | null>(null);

  readonly saved = output<DealRequest>();
  readonly cancelled = output<void>();

  protected readonly personText = personText;
  protected readonly form = new FormGroup({
    dealDate: new FormControl('', { nonNullable: true }),
    property: new FormControl('', { nonNullable: true }),
    renter: new FormControl('', { nonNullable: true }),
    type: new FormControl<DealType | ''>('', { nonNullable: true }),
    gross: new FormControl('', { nonNullable: true }),
    sharePercent: new FormControl('', { nonNullable: true }),
    closedByMemberId: new FormControl('', { nonNullable: true }),
    coordinatorMemberId: new FormControl('', { nonNullable: true }),
  });

  private readonly typingError = signal<string | null>(null);
  protected readonly shownError = computed(() => this.typingError() ?? this.error());
  protected readonly title = computed(() => (this.deal() ? 'Change deal' : 'Log a deal'));

  ngOnInit(): void {
    const deal = this.deal();
    this.form.setValue({
      dealDate: deal?.dealDate ?? this.options().today,
      property: deal?.property ?? '',
      renter: deal?.renter ?? '',
      type: deal?.type ?? '',
      gross: deal ? String(deal.gross) : '',
      sharePercent: deal ? String(deal.sharePercent) : '',
      closedByMemberId: deal?.closedByMemberId ?? '',
      coordinatorMemberId: deal?.coordinatorMemberId ?? '',
    });
  }

  /** Picking a type fills in its share; Service has no brokerage. */
  protected typeChosen(): void {
    const option = this.options().types.find((type) => type.type === this.form.controls.type.value);
    if (!option) return;
    this.form.controls.sharePercent.setValue(String(option.defaultSharePercent));
    if (option.type === 'Service') this.form.controls.gross.setValue('0');
  }

  protected save(): void {
    const value = this.form.getRawValue();
    const gross = Number(value.gross.trim());
    const share = value.sharePercent.trim() === '' ? null : Number(value.sharePercent.trim());
    const problem = !value.type
      ? 'Choose the type of deal.'
      : value.gross.trim() === '' || !Number.isFinite(gross)
        ? 'Enter the gross brokerage: ₹0 or more, to the paisa.'
        : share !== null && !Number.isFinite(share)
          ? 'Enter the share as 0 to 100%, to two decimals.'
          : !value.closedByMemberId
            ? 'Choose whose deal this is.'
            : null;
    this.typingError.set(problem);
    if (problem || !value.type) return;
    this.saved.emit({
      dealDate: value.dealDate,
      property: value.property,
      renter: value.renter.trim() === '' ? null : value.renter,
      type: value.type,
      gross,
      sharePercent: share,
      closedByMemberId: value.closedByMemberId,
      coordinatorMemberId: value.coordinatorMemberId || null,
    });
  }
}
