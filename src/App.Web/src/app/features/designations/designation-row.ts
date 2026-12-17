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
import { lucidePencil, lucideTrash2 } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';
import { Observable, firstValueFrom } from 'rxjs';

import { problemMessage } from '../../core/problem';
import { ConfirmDialog } from '../../shared/ui/confirm-dialog';
import { ErrorAlert } from '../../shared/ui/error-alert';
import { DesignationsApi } from './designations.api';
import { deleteText } from './designations.format';
import { Designation, Designations } from './designations.models';

type Mode = 'view' | 'rename' | 'delete';

/** One designation in the list: its name and how many people have it, with rename and delete (AC-1 to AC-4). */
@Component({
  selector: 'app-designation-row',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmButtonImports,
    HlmInputImports,
    HlmLabelImports,
    ConfirmDialog,
    ErrorAlert,
  ],
  providers: [provideIcons({ lucidePencil, lucideTrash2 })],
  template: `
    <li class="flex flex-col gap-2 px-5 py-3">
      @if (mode() === 'rename') {
        <form
          class="flex flex-col gap-2 md:flex-row md:items-end"
          (submit)="$event.preventDefault(); rename()"
        >
          <div class="flex flex-1 flex-col gap-1.5">
            <label hlmLabel [for]="'designation-' + designation().id" class="text-text-secondary"
              >Designation name</label
            >
            <input
              hlmInput
              [id]="'designation-' + designation().id"
              [formControl]="name"
              maxlength="100"
              class="h-11 text-body"
            />
          </div>
          <div class="flex gap-2">
            <button
              hlmBtn
              type="submit"
              class="h-11 flex-1 px-5 text-body md:flex-none"
              [disabled]="busy()"
            >
              Save
            </button>
            <button
              hlmBtn
              variant="outline"
              type="button"
              class="h-11 flex-1 px-5 text-body md:flex-none"
              (click)="cancel()"
            >
              Cancel
            </button>
          </div>
        </form>
      } @else {
        <div class="flex min-h-11 items-center justify-between gap-3">
          <div class="flex min-w-0 flex-col">
            <span class="truncate font-semibold">{{ designation().name }}</span>
            <span class="text-sm text-text-muted">{{ peopleText() }}</span>
          </div>
          <div class="flex shrink-0 gap-1">
            <button
              hlmBtn
              variant="ghost"
              size="icon"
              type="button"
              class="size-11 text-text-muted"
              [attr.aria-label]="'Rename ' + designation().name"
              (click)="start('rename')"
            >
              <ng-icon name="lucidePencil" size="18" aria-hidden="true" />
            </button>
            <button
              hlmBtn
              variant="ghost"
              size="icon"
              type="button"
              class="size-11 text-text-muted"
              [attr.aria-label]="'Delete ' + designation().name"
              (click)="start('delete')"
            >
              <ng-icon name="lucideTrash2" size="18" aria-hidden="true" />
            </button>
          </div>
        </div>
      }
      <app-error-alert [message]="error()" />
    </li>

    <app-confirm-dialog
      [open]="mode() === 'delete'"
      [title]="'Delete ' + designation().name + '?'"
      [description]="deleteText()"
      confirmLabel="Delete designation"
      [busy]="busy()"
      (confirmed)="remove()"
      (cancelled)="cancel()"
    />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DesignationRow {
  private readonly api = inject(DesignationsApi);

  readonly designation = input.required<Designation>();
  readonly changed = output<Designations>();

  protected readonly mode = signal<Mode>('view');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly name = new FormControl('', { nonNullable: true });

  protected readonly deleteText = computed(() => deleteText(this.designation()));
  protected readonly peopleText = computed(() => {
    const people = this.designation().people;
    return people === 0 ? 'Nobody yet' : people === 1 ? '1 person' : `${people} people`;
  });

  protected start(mode: Mode): void {
    this.error.set(null);
    this.name.setValue(this.designation().name);
    this.mode.set(mode);
  }

  protected cancel(): void {
    this.mode.set('view');
  }

  protected rename(): Promise<void> {
    return this.run(this.api.rename(this.designation().id, this.name.value));
  }

  protected remove(): Promise<void> {
    return this.run(this.api.remove(this.designation().id));
  }

  private async run(request: Observable<Designations>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const list = await firstValueFrom(request);
      this.mode.set('view');
      this.changed.emit(list);
    } catch (error) {
      this.error.set(problemMessage(error));
      if (this.mode() === 'delete') this.mode.set('view');
    } finally {
      this.busy.set(false);
    }
  }
}
