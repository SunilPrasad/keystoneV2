import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideX } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { RolesApi } from './roles.api';
import { Role, Roles } from './roles.models';

/**
 * A member's roles on their page (REQ-SETUP-004): shown to Admins only, who can give and take roles here as on the
 * Roles screen. Nobody changes their own roles (AC-6).
 */
@Component({
  selector: 'app-member-roles',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmButtonImports,
    HlmLabelImports,
    HlmNativeSelectImports,
    ErrorAlert,
  ],
  providers: [provideIcons({ lucideX })],
  template: `
    <section
      class="flex flex-col gap-4 rounded-card border border-border bg-surface p-5 md:p-7"
      aria-label="Roles"
    >
      <h2 class="text-lg font-semibold">Roles</h2>
      <app-error-alert [message]="error()" />
      @if (roles()) {
        <ul class="flex flex-wrap gap-2">
          @for (role of held(); track role.id) {
            <li
              class="flex min-h-11 items-center gap-1 rounded-full bg-accent-tint py-1 pl-3 text-sm font-medium text-accent-dark"
              [class.pr-3]="isMe()"
              [class.pr-1]="!isMe()"
            >
              {{ role.name }}
              @if (!isMe()) {
                <button
                  type="button"
                  class="flex size-9 items-center justify-center rounded-full hover:bg-surface"
                  [attr.aria-label]="'Take ' + role.name + ' from ' + name()"
                  [disabled]="busy()"
                  (click)="take(role)"
                >
                  <ng-icon name="lucideX" size="16" aria-hidden="true" />
                </button>
              }
            </li>
          } @empty {
            <li class="text-sm text-text-muted">
              No roles yet, so {{ name() }} has no access to Keystone.
            </li>
          }
        </ul>
        @if (isMe()) {
          <p class="text-sm text-text-muted">You can't change your own roles: ask another Admin.</p>
        } @else if (notHeld().length > 0) {
          <form
            class="flex flex-col gap-2 md:flex-row md:items-end"
            (submit)="$event.preventDefault(); give()"
          >
            <div class="flex flex-1 flex-col gap-1.5">
              <label hlmLabel for="member-new-role" class="text-text-secondary">Give a role</label>
              <hlm-native-select
                class="w-full"
                selectId="member-new-role"
                [formControl]="newRole"
                selectClass="h-11 bg-surface text-body"
              >
                <option hlmNativeSelectOption value="">Choose a role</option>
                @for (role of notHeld(); track role.id) {
                  <option hlmNativeSelectOption [value]="role.id">{{ role.name }}</option>
                }
              </hlm-native-select>
            </div>
            <button
              hlmBtn
              variant="outline"
              type="submit"
              class="h-11 px-5 text-body"
              [disabled]="busy()"
            >
              Give role
            </button>
          </form>
        }
      } @else if (!error()) {
        <p class="text-body text-text-muted">Loading roles…</p>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemberRoles implements OnInit {
  private readonly api = inject(RolesApi);

  readonly memberId = input.required<string>();
  readonly name = input.required<string>();
  readonly isMe = input(false);

  protected readonly roles = signal<Roles | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly newRole = new FormControl('', { nonNullable: true });

  protected readonly held = computed(() =>
    (this.roles()?.roles ?? []).filter((role) => this.has(role)),
  );
  protected readonly notHeld = computed(() =>
    (this.roles()?.roles ?? []).filter((role) => !this.has(role)),
  );

  ngOnInit(): Promise<void> {
    return this.run(this.api.list());
  }

  protected async give(): Promise<void> {
    if (!this.newRole.value) {
      this.error.set('Choose a role.');
      return;
    }

    await this.run(this.api.give(this.newRole.value, this.memberId()));
    if (!this.error()) {
      this.newRole.setValue('');
    }
  }

  protected take(role: Role): Promise<void> {
    return this.run(this.api.take(role.id, this.memberId()));
  }

  private has(role: Role): boolean {
    return role.people.some((person) => person.memberId === this.memberId());
  }

  private async run(request: Observable<Roles>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.roles.set(await firstValueFrom(request));
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
