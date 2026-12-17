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
import { Session } from '../../core/session';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { PageHeader } from '../../shared/ui/page-header';
import { SuggestionChips } from '../../shared/ui/suggestion-chips';
import { RoleCard } from './role-card';
import { RolesApi } from './roles.api';
import { suggestedRoles } from './roles.format';
import { Roles } from './roles.models';

/** REQ-SETUP-004: Team setup › Roles. Only reachable with "Manage roles", which only Admins have; the API checks again. */
@Component({
  selector: 'app-roles-page',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    ErrorAlert,
    PageHeader,
    RoleCard,
    SuggestionChips,
  ],
  providers: [provideIcons({ lucidePlus })],
  templateUrl: './roles-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RolesPage implements OnInit {
  private readonly api = inject(RolesApi);

  protected readonly me = inject(Session).me;
  protected readonly roles = signal<Roles | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly addError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly newRole = new FormControl('', { nonNullable: true });
  protected readonly suggestions = suggestedRoles;
  protected readonly names = computed(() => (this.roles()?.roles ?? []).map((role) => role.name));

  async ngOnInit(): Promise<void> {
    try {
      this.roles.set(await firstValueFrom(this.api.list()));
    } catch (error) {
      this.loadError.set(problemMessage(error));
    }
  }

  /** A new role, typed or a picked suggestion, starts with no accesses; the Admin ticks them on its card. */
  protected async addRole(suggestion?: string): Promise<void> {
    this.busy.set(true);
    this.addError.set(null);
    try {
      this.roles.set(
        await firstValueFrom(
          this.api.create({ name: suggestion ?? this.newRole.value, accesses: [] }),
        ),
      );
      if (!suggestion) this.newRole.setValue('');
    } catch (error) {
      this.addError.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
