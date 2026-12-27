import { Component, input, output, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { GameTask } from '../../../core/api/models';
import { AnswerDraft } from './answer';

/** Matching: pick the partner for each item from the shuffled targets. */
@Component({
  selector: 'app-matching-task',
  imports: [TranslocoDirective],
  host: { class: 'block' }, // the page spaces its children with margins, which inline elements ignore
  template: `
    <ul *transloco="let t" class="space-y-3">
      @for (option of task().options; track option.id) {
        <li class="card flex flex-col gap-2 p-4 sm:flex-row sm:items-center sm:justify-between">
          <span class="font-semibold">{{ option.label }}</span>
          <select
            class="field sm:w-56"
            [attr.aria-label]="t('game.matchFor', { item: option.label })"
            [disabled]="disabled()"
            (change)="set(option.id, $any($event.target).value)"
            data-testid="match-select"
          >
            <option value="">{{ t('game.choose') }}</option>
            @for (target of task().matchTargets ?? []; track target) {
              <option [value]="target">{{ target }}</option>
            }
          </select>
        </li>
      }
    </ul>
  `,
})
export class MatchingTask {
  readonly task = input.required<GameTask>();
  readonly disabled = input(false);
  readonly draftChange = output<AnswerDraft>();

  private readonly answers = signal<Record<string, string>>({});

  protected set(optionId: string, value: string): void {
    const answers = { ...this.answers(), [optionId]: value };
    this.answers.set(answers);
    const complete = this.task().options.every((o) => !!answers[o.id]);
    this.draftChange.emit({ selectedOptionIds: [], textAnswers: answers, complete });
  }
}
