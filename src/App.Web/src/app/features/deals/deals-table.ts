import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucidePencil, lucideTrash2 } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';

import { longDate, money } from '../../shared/format';
import { Deal } from './deals.models';

/** REQ-DEAL-001 AC-5: the month's deals, newest first; a table on desktop and a card per deal on phone. */
@Component({
  selector: 'app-deals-table',
  imports: [NgTemplateOutlet, NgIcon, HlmButtonImports],
  providers: [provideIcons({ lucidePencil, lucideTrash2 })],
  templateUrl: './deals-table.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DealsTable {
  readonly deals = input.required<Deal[]>();

  readonly edit = output<Deal>();
  readonly remove = output<Deal>();

  protected readonly canChangeAny = computed(() => this.deals().some((deal) => deal.canChange));
  protected readonly showCoordinator = computed(() =>
    this.deals().some((deal) => deal.coordinatorName),
  );

  protected readonly money = money;
  protected readonly longDate = longDate;
}
