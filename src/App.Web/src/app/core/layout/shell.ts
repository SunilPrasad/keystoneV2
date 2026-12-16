import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideBuilding2,
  lucideContact,
  lucideHandshake,
  lucideHouse,
  lucideLogOut,
  lucideTarget,
  lucideUsers,
} from '@ng-icons/lucide';
import { catchError, of } from 'rxjs';

import { CompanyApi } from '../../features/company/company.api';
import { Session } from '../session';

interface NavItem {
  label: string;
  path: string;
  icon: string;
  permission?: string;
}

/** The app frame (design system: layout): sidebar on desktop, bottom bar on phone, company and year in the header. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, NgIcon],
  providers: [
    provideIcons({
      lucideBuilding2,
      lucideContact,
      lucideHandshake,
      lucideHouse,
      lucideLogOut,
      lucideTarget,
      lucideUsers,
    }),
  ],
  templateUrl: './shell.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Shell {
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  protected readonly me = this.session.me;
  protected readonly summary = toSignal(
    inject(CompanyApi)
      .summary()
      .pipe(catchError(() => of(null))),
  );

  private readonly items: NavItem[] = [
    { label: 'Home', path: '/', icon: 'lucideHouse' },
    {
      label: 'Company',
      path: '/team-setup/company',
      icon: 'lucideBuilding2',
      permission: 'settings.manage',
    },
    {
      label: 'Teams',
      path: '/team-setup/teams',
      icon: 'lucideUsers',
      permission: 'organisation.manage',
    },
    {
      label: 'Members',
      path: '/team-setup/members',
      icon: 'lucideContact',
      permission: 'members.view',
    },
    {
      label: 'Deals',
      path: '/deals',
      icon: 'lucideHandshake',
      permission: 'members.view',
    },
    {
      label: 'Targets',
      path: '/plan/targets',
      icon: 'lucideTarget',
      permission: 'members.view',
    },
  ];

  protected readonly nav = computed(() => {
    this.me();
    return this.items.filter((item) => !item.permission || this.session.can(item.permission));
  });

  protected async signOut(): Promise<void> {
    await this.session.signOut();
    await this.router.navigate(['/sign-in']);
  }
}
