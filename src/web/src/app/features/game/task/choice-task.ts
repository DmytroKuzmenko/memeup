import { Component, computed, input, output, signal } from '@angular/core';
import { GameTask } from '../../../core/api/models';
import { AnswerDraft } from './answer';

/** TextChoice and ImageChoice: select one or more options. */
@Component({
  selector: 'app-choice-task',
  host: { class: 'block' }, // the page spaces its children with margins, which inline elements ignore
  template: `
    <div class="grid gap-3" [class.sm:grid-cols-2]="isImage()" role="group">
      @for (option of task().options; track option.id) {
        <button
          type="button"
          class="card flex items-center gap-3 p-4 text-left transition hover:border-accent"
          [class.border-accent]="selected().has(option.id)"
          [class.ring-2]="selected().has(option.id)"
          [class.ring-accent]="selected().has(option.id)"
          [attr.aria-pressed]="selected().has(option.id)"
          [disabled]="disabled()"
          (click)="toggle(option.id)"
          data-testid="choice-option"
        >
          @if (option.imageUrl) {
            <img
              [src]="option.imageUrl"
              [alt]="option.label"
              class="h-32 w-full rounded-lg object-cover"
            />
          }
          <span class="font-medium" [class.sr-only]="isImage() && option.imageUrl">{{
            option.label
          }}</span>
        </button>
      }
    </div>
  `,
})
export class ChoiceTask {
  readonly task = input.required<GameTask>();
  readonly disabled = input(false);
  readonly draftChange = output<AnswerDraft>();

  protected readonly selected = signal(new Set<string>());
  protected readonly isImage = computed(() => this.task().type === 'ImageChoice');

  protected toggle(id: string): void {
    const next = new Set(this.selected());
    if (!next.delete(id)) {
      next.add(id);
    }
    this.selected.set(next);
    this.draftChange.emit({
      selectedOptionIds: [...next],
      textAnswers: {},
      complete: next.size > 0,
    });
  }
}
