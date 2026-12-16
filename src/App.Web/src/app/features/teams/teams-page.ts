import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleAlert, lucidePlus, lucideUsers } from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { PageHeader } from '../../shared/ui/page-header';
import { TeamCard } from './team-card';
import { TeamsApi } from './teams.api';
import { Teams } from './teams.models';

/** REQ-SETUP-002: Team setup › Teams. Only reachable with "Manage teams and pods"; the API checks again. */
@Component({
  selector: 'app-teams-page',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmAlertImports,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    PageHeader,
    TeamCard,
  ],
  providers: [provideIcons({ lucideCircleAlert, lucidePlus, lucideUsers })],
  templateUrl: './teams-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamsPage implements OnInit {
  private readonly api = inject(TeamsApi);

  protected readonly teams = signal<Teams | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly addError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly newTeam = new FormControl('', { nonNullable: true });

  async ngOnInit(): Promise<void> {
    try {
      this.teams.set(await firstValueFrom(this.api.list()));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  protected async addTeam(): Promise<void> {
    this.busy.set(true);
    this.addError.set(null);
    try {
      this.teams.set(await firstValueFrom(this.api.addTeam(this.newTeam.value)));
      this.newTeam.setValue('');
    } catch (error) {
      this.addError.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
