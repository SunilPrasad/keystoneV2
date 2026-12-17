import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucidePencil, lucideTrash2, lucideX } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { ConfirmDialog } from '../../shared/ui/confirm-dialog';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { RoleAccessEditor } from './role-access-editor';
import { RolesApi } from './roles.api';
import { Access, Role, RolePerson, RoleRequest, Roles } from './roles.models';
import { accessText, deleteText } from './roles.format';

type Mode = 'view' | 'rename' | 'accesses' | 'delete';

/** One role on Team setup › Roles (REQ-SETUP-004): its accesses and the people who have it. */
@Component({
  selector: 'app-role-card',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    HlmNativeSelectImports,
    ConfirmDialog,
    ErrorAlert,
    RoleAccessEditor,
  ],
  providers: [provideIcons({ lucidePencil, lucideTrash2, lucideX })],
  templateUrl: './role-card.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RoleCard {
  private readonly api = inject(RolesApi);

  readonly role = input.required<Role>();
  readonly accesses = input.required<Access[]>();
  readonly people = input.required<RolePerson[]>();
  /** The signed-in Admin, who can't change their own roles (AC-6). */
  readonly myMemberId = input.required<string>();
  /** The whole Roles screen as the API returned it after a change. */
  readonly changed = output<Roles>();

  protected readonly mode = signal<Mode>('view');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly name = new FormControl('', { nonNullable: true });
  protected readonly newPerson = new FormControl('', { nonNullable: true });

  protected readonly accessLines = computed(() =>
    this.role().accesses.map((granted) => accessText(granted, this.accesses())),
  );
  protected readonly canBeGiven = computed(() =>
    this.people().filter(
      (person) =>
        person.memberId !== this.myMemberId() &&
        !this.role().people.some((holder) => holder.memberId === person.memberId),
    ),
  );
  protected readonly deleteText = computed(() => deleteText(this.role()));
  protected readonly hasMe = computed(() =>
    this.role().people.some((person) => person.memberId === this.myMemberId()),
  );

  protected start(mode: Mode): void {
    this.error.set(null);
    if (mode === 'rename') {
      this.name.setValue(this.role().name);
    }

    this.mode.set(mode);
  }

  protected cancel(): void {
    this.error.set(null);
    this.mode.set('view');
  }

  protected rename(): Promise<void> {
    return this.run(this.api.change(this.role().id, this.request(this.name.value)));
  }

  protected saveAccesses(accesses: RoleRequest['accesses']): Promise<void> {
    return this.run(this.api.change(this.role().id, { name: this.role().name, accesses }));
  }

  protected remove(): Promise<void> {
    return this.run(this.api.remove(this.role().id));
  }

  protected async give(): Promise<void> {
    if (!this.newPerson.value) {
      this.error.set('Choose a person.');
      return;
    }

    await this.run(this.api.give(this.role().id, this.newPerson.value));
    if (!this.error()) {
      this.newPerson.setValue('');
    }
  }

  protected take(person: RolePerson): Promise<void> {
    return this.run(this.api.take(this.role().id, person.memberId));
  }

  /** A rename keeps the role's accesses as they are. */
  private request(name: string): RoleRequest {
    return {
      name,
      accesses: this.role().accesses.map((granted) => ({
        code: granted.code,
        scope: granted.scope,
      })),
    };
  }

  /** Sends one change; on success the page shows the returned screen, on failure the API's own words. */
  private async run(request: Observable<Roles>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const roles = await firstValueFrom(request);
      this.mode.set('view');
      this.changed.emit(roles);
    } catch (error) {
      this.error.set(problemMessage(error));
      if (this.mode() === 'delete') {
        this.mode.set('view');
      }
    } finally {
      this.busy.set(false);
    }
  }
}
