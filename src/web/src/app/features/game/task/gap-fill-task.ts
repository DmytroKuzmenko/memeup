import { Component, computed, input, output, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { GameTask } from '../../../core/api/models';
import { AnswerDraft, gapSegments } from './answer';

/** GapFill: type the missing word(s) directly into the sentence. */
@Component({
  selector: 'app-gap-fill-task',
  imports: [TranslocoDirective],
  host: { class: 'block' }, // the page spaces its children with margins, which inline elements ignore
  template: `
    <div *transloco="let t">
      @if (segments(); as parts) {
        <p class="text-xl leading-loose">
          @for (part of parts; track $index) {
            @if (part.kind === 'text') {
              <span>{{ part.text }}</span>
            } @else {
              <input
                class="mx-1 inline-block w-40 rounded-lg border-b-2 border-accent bg-surface px-2 py-1 text-center"
                [attr.aria-label]="t('game.gap', { n: part.index + 1 })"
                [disabled]="disabled()"
                (input)="set(part.optionId, $any($event.target).value)"
                autocomplete="off"
                autocapitalize="off"
                spellcheck="false"
                data-testid="gap-input"
              />
            }
          }
        </p>
      } @else {
        <div class="space-y-3">
          @for (option of task().options; track option.id) {
            <label class="block">
              <span class="mb-1 block text-sm text-muted">{{ option.label }}</span>
              <input
                class="field"
                [disabled]="disabled()"
                (input)="set(option.id, $any($event.target).value)"
                data-testid="gap-input"
              />
            </label>
          }
        </div>
      }
    </div>
  `,
})
export class GapFillTask {
  readonly task = input.required<GameTask>();
  readonly disabled = input(false);
  readonly draftChange = output<AnswerDraft>();

  /** Null: the header has no matching blanks, so render one labelled input per option. */
  protected readonly segments = computed(() =>
    gapSegments(
      this.task().headerText,
      this.task().options.map((o) => o.id),
    ),
  );

  /** The sentence itself is the prompt; the parent hides the header when it is shown inline. */
  readonly headerInline = computed(() => this.segments() !== null);

  private readonly answers = signal<Record<string, string>>({});

  protected set(optionId: string, value: string): void {
    const answers = { ...this.answers(), [optionId]: value };
    this.answers.set(answers);
    const complete = this.task().options.every((o) => (answers[o.id] ?? '').trim().length > 0);
    this.draftChange.emit({ selectedOptionIds: [], textAnswers: answers, complete });
  }
}
