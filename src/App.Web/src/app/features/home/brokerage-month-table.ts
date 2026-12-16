import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { money } from '../../shared/format';
import { monthTag, percent, zoneClass } from './home.format';
import { BrokerageMonth, BrokerageTotal } from './home.models';

/**
 * REQ-HOME-001 section 5, the month table: each month of the financial year, the FY total row and a note on what
 * Pod Pay and the target are. Pod Pay shows only to viewers who may see pay.
 */
@Component({
  selector: 'app-brokerage-month-table',
  templateUrl: './brokerage-month-table.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BrokerageMonthTable {
  readonly months = input.required<BrokerageMonth[]>();
  readonly total = input.required<BrokerageTotal>();
  readonly financialYear = input.required<string>();
  /** The reporting month, highlighted. */
  readonly month = input.required<string>();

  protected readonly showPodPay = computed(() => this.total().podPay !== null);

  protected readonly money = money;
  protected readonly monthTag = monthTag;
  protected readonly percent = percent;
  protected readonly zoneClass = zoneClass;

  /** A rupee amount, or "—" for a month not reported yet. */
  protected amount(value: number | null): string {
    return value === null ? '—' : money(value);
  }
}
