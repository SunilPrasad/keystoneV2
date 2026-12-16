import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleAlert, lucideCircleCheck, lucideLoaderCircle } from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';

import { problemMessage } from '../../core/problem';
import { PageHeader } from '../../shared/ui/page-header';
import { CompanyApi } from './company.api';
import { CompanySettings, DayOfWeek } from './company.models';
import {
  monthLabel,
  monthOptions,
  timeZoneOptions,
  upcomingMonths,
  weeklyOffOptions,
} from './company-options';

/** REQ-SETUP-001: Team setup › Company. Only reachable with "Change company settings"; the API checks again. */
@Component({
  selector: 'app-company-settings-page',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmAlertImports,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    HlmNativeSelectImports,
    PageHeader,
  ],
  providers: [provideIcons({ lucideCircleAlert, lucideCircleCheck, lucideLoaderCircle })],
  templateUrl: './company-settings-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CompanySettingsPage implements OnInit {
  private readonly api = inject(CompanyApi);

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(200), Validators.pattern(/\S/)]],
    timeZone: ['', Validators.required],
    // A native <select> holds text, so the month is '1'..'12' and "no weekly off day" is ''.
    financialYearStartMonth: ['4', Validators.required],
    weeklyOffDay: [''],
    weeklyOffFromMonth: ['', Validators.required],
  });

  protected readonly settings = signal<CompanySettings | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected readonly busy = signal(false);

  protected readonly months = monthOptions;
  protected readonly weeklyOff = weeklyOffOptions;
  protected readonly timeZones = computed(() =>
    timeZoneOptions(this.settings()?.timeZone ?? 'Asia/Kolkata'),
  );
  protected readonly fromMonths = computed(() =>
    upcomingMonths(this.settings()?.currentMonth ?? '2026-01'),
  );
  protected readonly monthLabel = monthLabel;

  async ngOnInit(): Promise<void> {
    try {
      this.apply(await firstValueFrom(this.api.settings()));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  protected async save(): Promise<void> {
    this.saved.set(false);
    this.saveError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    try {
      const value = this.form.getRawValue();
      this.apply(
        await firstValueFrom(
          this.api.save({
            ...value,
            name: value.name.trim(),
            financialYearStartMonth: Number(value.financialYearStartMonth),
            weeklyOffDay: (value.weeklyOffDay || null) as DayOfWeek | null,
          }),
        ),
      );
      this.saved.set(true);
    } catch (error) {
      this.saveError.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected showError(control: 'name'): boolean {
    const field = this.form.controls[control];
    return field.invalid && field.touched;
  }

  private apply(settings: CompanySettings): void {
    this.settings.set(settings);
    this.form.reset({
      name: settings.name,
      timeZone: settings.timeZone,
      financialYearStartMonth: String(settings.financialYearStartMonth),
      weeklyOffDay: settings.weeklyOffDay ?? '',
      weeklyOffFromMonth: settings.currentMonth,
    });
    if (settings.financialYearLocked) {
      this.form.controls.financialYearStartMonth.disable();
    } else {
      this.form.controls.financialYearStartMonth.enable();
    }
  }
}
