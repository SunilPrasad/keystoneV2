import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { HlmButtonImports } from '@spartan-ng/helm/button';

import { monthLabel } from '../../shared/calendar';
import { money } from '../members/member-format';
import { TargetOverrideForm } from './target-override-form';
import { TeamTarget } from './targets.models';

/** REQ-PLAN-001 AC-4: the team's target for the month, with "Set team target". */
@Component({
  selector: 'app-team-target-card',
  imports: [HlmButtonImports, TargetOverrideForm],
  templateUrl: './team-target-card.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamTargetCard {
  readonly team = input.required<TeamTarget>();
  readonly month = input.required<string>();
  readonly editing = input(false);
  readonly busy = input(false);
  readonly error = input<string | null>(null);

  readonly edit = output<void>();
  /** The new override, or null to clear it. */
  readonly saved = output<number | null>();
  readonly cancelled = output<void>();

  protected readonly money = money;
  protected readonly monthLabel = monthLabel;
}
