import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { money } from '../../shared/format';
import { PodDeals } from './deals.models';

/** REQ-DEAL-001 AC-5: each pod's net brokerage next to its pod target for the month. */
@Component({
  selector: 'app-pod-deals-list',
  template: `
    <section class="flex flex-col gap-3" aria-label="Pods against target">
      <h2 class="text-sm font-semibold text-text-secondary">Pods against their target</h2>
      <ul class="grid gap-3 md:grid-cols-2">
        @for (pod of pods(); track pod.podId) {
          <li class="flex flex-col gap-2 rounded-card border border-border bg-surface p-4">
            <div class="flex items-baseline justify-between gap-3">
              <span class="font-semibold">{{ pod.podName }}</span>
              <span class="text-sm text-text-secondary">
                {{ pod.dealsRented }} {{ pod.dealsRented === 1 ? 'deal' : 'deals' }}
              </span>
            </div>
            <p class="text-body">
              <span class="font-semibold tabular-nums">{{ money(pod.netBrokerage) }}</span>
              <span class="text-text-secondary">
                of <span class="tabular-nums">{{ money(pod.target) }}</span> pod target
              </span>
            </p>
          </li>
        }
      </ul>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PodDealsList {
  readonly pods = input.required<PodDeals[]>();

  protected readonly money = money;
}
