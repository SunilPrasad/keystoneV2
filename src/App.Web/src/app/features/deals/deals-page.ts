import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideInfo, lucidePlus } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { Option, monthLabel, shiftMonth, upcomingMonths } from '../../shared/calendar';
import { money } from '../../shared/format';
import { ConfirmDialog } from '../../shared/ui/confirm-dialog';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { PageHeader } from '../../shared/ui/page-header';
import { DealForm } from './deal-form';
import { DealTiles } from './deal-tiles';
import { DealsApi } from './deals.api';
import { Deal, DealRequest, Deals } from './deals.models';
import { DealsTable } from './deals-table';
import { PodDealsList } from './pod-deals-list';

/** What the form is doing: logging a new deal, or changing one. */
type Editing = { kind: 'new' } | { kind: 'change'; deal: Deal } | null;

/**
 * REQ-DEAL-001: the Deals page for one team and month. The page loads and saves; each section is its own component
 * (tiles, pods against target, the deal form, the deals table). Deals are logged for this month only.
 */
@Component({
  selector: 'app-deals-page',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmButtonImports,
    HlmLabelImports,
    HlmNativeSelectImports,
    ConfirmDialog,
    ErrorAlert,
    PageHeader,
    DealForm,
    DealTiles,
    DealsTable,
    PodDealsList,
  ],
  providers: [provideIcons({ lucideInfo, lucidePlus })],
  templateUrl: './deals-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DealsPage implements OnInit {
  private readonly api = inject(DealsApi);

  protected readonly screen = signal<Deals | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly editing = signal<Editing>(null);
  protected readonly removing = signal<Deal | null>(null);

  protected readonly teamControl = new FormControl('', { nonNullable: true });
  protected readonly monthControl = new FormControl('', { nonNullable: true });

  protected readonly monthLabel = monthLabel;

  /** The past year (read-only) and this month; deals are never logged ahead. */
  protected readonly months = computed<Option<string>[]>(() => {
    const current = this.screen()?.currentMonth;
    if (!current) return [];
    return upcomingMonths(shiftMonth(current, -12), 13)
      .reverse()
      .map((option) => ({
        value: option.value,
        label: option.value === current ? `${option.label} (this month)` : option.label,
      }));
  });

  protected readonly changing = computed(() => {
    const editing = this.editing();
    return editing?.kind === 'change' ? editing.deal : null;
  });

  protected readonly removeText = computed(() => {
    const deal = this.removing();
    return deal
      ? `${deal.property}, ${money(deal.net)} net, will leave this month's totals. The change history keeps it.`
      : '';
  });

  async ngOnInit(): Promise<void> {
    try {
      this.show(await firstValueFrom(this.api.get(null, null)));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  /** Loads the team and month picked at the top. */
  protected async choose(): Promise<void> {
    this.cancel();
    try {
      this.show(
        await firstValueFrom(this.api.get(this.teamControl.value, this.monthControl.value)),
      );
    } catch (error) {
      this.error.set(problemMessage(error));
    }
  }

  protected startLogging(): void {
    this.error.set(null);
    this.editing.set({ kind: 'new' });
  }

  protected startChanging(deal: Deal): void {
    this.error.set(null);
    this.editing.set({ kind: 'change', deal });
  }

  protected cancel(): void {
    this.error.set(null);
    this.editing.set(null);
  }

  protected save(request: DealRequest): Promise<void> {
    const deal = this.changing();
    return this.run(deal ? this.api.change(deal.id, request) : this.api.log(request), () =>
      this.editing.set(null),
    );
  }

  protected confirmRemove(): Promise<void> {
    const deal = this.removing();
    if (!deal) return Promise.resolve();
    return this.run(this.api.remove(deal.id), () => this.removing.set(null));
  }

  private show(screen: Deals): void {
    this.screen.set(screen);
    this.teamControl.setValue(screen.teamId ?? '', { emitEvent: false });
    this.monthControl.setValue(screen.month, { emitEvent: false });
  }

  /** Every change answers with the whole page, so it shows exactly what was saved. */
  private async run(call: Observable<Deals>, done: () => void): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.show(await firstValueFrom(call));
      done();
    } catch (error) {
      this.error.set(problemMessage(error));
      this.removing.set(null);
    } finally {
      this.busy.set(false);
    }
  }
}
