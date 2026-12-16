import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideTriangleAlert } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';

import { monthLabel } from '../../shared/calendar';
import { money } from '../members/member-format';
import { TargetOverrideForm } from './target-override-form';
import { times } from './targets.format';
import { PodTarget } from './targets.models';

/** One pod's new override, or null to clear it. */
export interface PodOverride {
  pod: PodTarget;
  amount: number | null;
}

/**
 * REQ-PLAN-001 AC-1, AC-3, AC-7, AC-11: each pod's Pod Pay, calculated target, override, pod target and zones,
 * with "Set pod target". A table on desktop and a card per pod on phone.
 */
@Component({
  selector: 'app-pod-targets-table',
  imports: [NgTemplateOutlet, NgIcon, HlmButtonImports, TargetOverrideForm],
  providers: [provideIcons({ lucideTriangleAlert })],
  templateUrl: './pod-targets-table.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PodTargetsTable {
  readonly pods = input.required<PodTarget[]>();
  readonly month = input.required<string>();
  /** The team's target multiple, for the "Calculated (7× Pod Pay)" heading. */
  readonly multiple = input.required<number>();
  /** The pod whose target is being set, if any. */
  readonly editing = input<PodTarget | null>(null);
  readonly busy = input(false);
  readonly error = input<string | null>(null);

  readonly edit = output<PodTarget>();
  readonly saved = output<PodOverride>();
  readonly cancelled = output<void>();

  /** Pod Pay shows only to viewers who may see pay; the API sends null otherwise. */
  protected readonly showPodPay = computed(() => this.pods().some((pod) => pod.podPay !== null));
  protected readonly canSetAnyPod = computed(() => this.pods().some((pod) => pod.canSet));

  protected readonly money = money;
  protected readonly monthLabel = monthLabel;
  protected readonly times = times;
}
