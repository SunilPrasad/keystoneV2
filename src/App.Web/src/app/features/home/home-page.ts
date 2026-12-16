import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { Session } from '../../core/session';
import { PageHeader } from '../../shared/ui/page-header';

@Component({
  selector: 'app-home-page',
  imports: [PageHeader, RouterLink],
  template: `
    <app-page-header [title]="'Welcome, ' + (session.me()?.name ?? '')" />
    <div class="rounded-card border border-border bg-surface p-6 text-body text-text-muted">
      @if (session.can('settings.manage')) {
        Start by checking your
        <a routerLink="/team-setup/company" class="font-semibold text-accent hover:underline"
          >company settings</a
        >.
      } @else {
        Nothing to show here yet.
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomePage {
  protected readonly session = inject(Session);
}
