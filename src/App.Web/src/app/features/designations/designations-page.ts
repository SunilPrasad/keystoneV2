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
import { lucidePlus } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { PageHeader } from '../../shared/ui/page-header';
import { SuggestionChips } from '../../shared/ui/suggestion-chips';
import { DesignationRow } from './designation-row';
import { suggestedDesignations } from './designations.format';
import { DesignationsApi } from './designations.api';
import { Designations } from './designations.models';

/**
 * REQ-SETUP-008: Team setup › Designations, the company's own list of job titles. Only reachable with "Manage
 * designations", which only Admins have; the API checks again.
 */
@Component({
  selector: 'app-designations-page',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    ErrorAlert,
    PageHeader,
    DesignationRow,
    SuggestionChips,
  ],
  providers: [provideIcons({ lucidePlus })],
  templateUrl: './designations-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DesignationsPage implements OnInit {
  private readonly api = inject(DesignationsApi);

  protected readonly list = signal<Designations | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly addError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly newName = new FormControl('', { nonNullable: true });
  protected readonly suggestions = suggestedDesignations;
  protected readonly names = computed(() =>
    (this.list()?.designations ?? []).map((designation) => designation.name),
  );

  async ngOnInit(): Promise<void> {
    try {
      this.list.set(await firstValueFrom(this.api.list()));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  /** Adds the typed name, or a suggestion picked with one click. */
  protected async add(suggestion?: string): Promise<void> {
    this.busy.set(true);
    this.addError.set(null);
    try {
      this.list.set(await firstValueFrom(this.api.create(suggestion ?? this.newName.value)));
      if (!suggestion) this.newName.setValue('');
    } catch (error) {
      this.addError.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
