import { Component, computed, input, output, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { GameTask } from '../../../core/api/models';
import { AnswerDraft, FREE_ANSWER_MAX } from './answer';

/** Caption It / Explain the Joke: the Learner writes their own German answer; AI grades it against a rubric. */
@Component({
  selector: 'app-free-answer-task',
  imports: [TranslocoDirective],
  host: { class: 'block' }, // the page spaces its children with margins, which inline elements ignore
  template: `
    <label class="block" *transloco="let t">
      <span class="mb-1 block text-sm text-muted">{{ t('game.freeAnswer.' + task().type) }}</span>
      <textarea
        class="field min-h-28"
        rows="4"
        lang="de"
        [attr.maxlength]="max"
        [disabled]="disabled()"
        (input)="set($any($event.target).value)"
        data-testid="free-answer"
      ></textarea>
      <span class="mt-1 block text-right text-xs text-muted" [class.text-danger]="length() > max">
        {{ length() }} / {{ max }}
      </span>
    </label>
  `,
})
export class FreeAnswerTask {
  readonly task = input.required<GameTask>();
  readonly disabled = input(false);
  readonly draftChange = output<AnswerDraft>();

  protected readonly max = FREE_ANSWER_MAX;
  private readonly text = signal('');
  protected readonly length = computed(() => this.text().length);

  protected set(value: string): void {
    this.text.set(value);
    const trimmed = value.trim();
    this.draftChange.emit({
      selectedOptionIds: [],
      textAnswers: {},
      freeText: value,
      complete: trimmed.length > 0 && value.length <= FREE_ANSWER_MAX,
    });
  }
}
