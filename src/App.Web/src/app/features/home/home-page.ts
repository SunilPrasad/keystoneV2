import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { Session } from '../../core/session';
import { monthLabel } from '../../shared/calendar';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { PageHeader } from '../../shared/ui/page-header';
import { BrokerageMonthTable } from './brokerage-month-table';
import { BrokerageTiles } from './brokerage-tiles';
import { CumulativeBrokerageChart } from './cumulative-brokerage-chart';
import { DealMixTable } from './deal-mix-table';
import { HomeApi } from './home.api';
import { Home } from './home.models';
import { MonthlyBrokerageChart } from './monthly-brokerage-chart';
import { TillDateCard } from './till-date-card';

/**
 * REQ-HOME-001 Team Home: the team's net brokerage against its target. The page loads; each section is its own
 * component, named as in the planning PDF. Members who can't see a whole team get the welcome card.
 */
@Component({
  selector: 'app-home-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    HlmLabelImports,
    HlmNativeSelectImports,
    ErrorAlert,
    PageHeader,
    TillDateCard,
    BrokerageTiles,
    MonthlyBrokerageChart,
    CumulativeBrokerageChart,
    BrokerageMonthTable,
    DealMixTable,
  ],
  templateUrl: './home-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomePage implements OnInit {
  private readonly api = inject(HomeApi);
  protected readonly session = inject(Session);

  protected readonly home = signal<Home | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly loading = signal(false);

  protected readonly teamControl = new FormControl('', { nonNullable: true });
  protected readonly monthControl = new FormControl('', { nonNullable: true });

  protected readonly isCurrentMonth = computed(() => {
    const home = this.home();
    return home !== null && home.month === home.currentMonth;
  });

  /** The reporting month's row of the month table. */
  protected readonly monthRow = computed(() => {
    const home = this.home();
    return home?.brokerage?.months.find((row) => row.month === home.month) ?? null;
  });

  /** Where the cumulative chart measures the gap: the last closed month, else the reporting month. */
  protected readonly gapMonth = computed(() => {
    const home = this.home();
    return home?.brokerage?.tillDate.closedThrough ?? home?.month ?? '';
  });

  protected readonly monthLabel = monthLabel;

  async ngOnInit(): Promise<void> {
    if (!this.session.can('members.view')) return;
    await this.load(null, null);
  }

  protected choose(): Promise<void> {
    return this.load(this.teamControl.value, this.monthControl.value);
  }

  private async load(teamId: string | null, month: string | null): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const home = await firstValueFrom(this.api.get(teamId, month));
      this.home.set(home);
      this.teamControl.setValue(home.teamId ?? '', { emitEvent: false });
      this.monthControl.setValue(home.month, { emitEvent: false });
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.loading.set(false);
    }
  }
}
