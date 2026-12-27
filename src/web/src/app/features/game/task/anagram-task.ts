import { Component, input, output, signal, OnInit } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { GameTask } from '../../../core/api/models';
import { AnswerDraft, anagramLetters } from './answer';

interface Tile {
  id: number;
  letter: string;
}

interface Word {
  optionId: string;
  pool: Tile[];
  picked: Tile[];
}

/** Anagram: tap letters in order to build the word. Tiles keep identity, so repeated letters work. */
@Component({
  selector: 'app-anagram-task',
  imports: [TranslocoDirective],
  host: { class: 'block' }, // the page spaces its children with margins, which inline elements ignore
  template: `
    <div *transloco="let t" class="space-y-6">
      @for (word of words(); track word.optionId; let w = $index) {
        <div class="space-y-3">
          <div
            class="flex min-h-14 flex-wrap items-center gap-2 rounded-xl border-2 border-dashed border-line p-2"
            [attr.aria-label]="t('game.anagramAnswer')"
            data-testid="anagram-answer"
          >
            @for (tile of word.picked; track tile.id) {
              <button
                type="button"
                class="tile bg-accent text-accent-ink"
                [disabled]="disabled()"
                (click)="unpick(w, tile)"
              >
                {{ tile.letter }}
              </button>
            } @empty {
              <span class="px-2 text-sm text-muted">{{ t('game.anagramHint') }}</span>
            }
          </div>
          <div class="flex flex-wrap gap-2">
            @for (tile of word.pool; track tile.id) {
              <button
                type="button"
                class="tile bg-surface"
                [disabled]="disabled()"
                (click)="pick(w, tile)"
                data-testid="anagram-tile"
              >
                {{ tile.letter }}
              </button>
            }
          </div>
        </div>
      }
    </div>
  `,
  styles: `
    .tile {
      min-width: 2.75rem;
      height: 2.75rem;
      border-radius: 0.75rem;
      border: 1px solid var(--color-line);
      font-weight: 700;
      font-size: 1.125rem;
    }
  `,
})
export class AnagramTask implements OnInit {
  readonly task = input.required<GameTask>();
  readonly disabled = input(false);
  readonly draftChange = output<AnswerDraft>();

  protected readonly words = signal<Word[]>([]);

  ngOnInit(): void {
    let id = 0;
    this.words.set(
      this.task().options.map((o) => ({
        optionId: o.id,
        pool: anagramLetters(o.label).map((letter) => ({ id: id++, letter })),
        picked: [],
      })),
    );
  }

  protected pick(index: number, tile: Tile): void {
    this.update(index, (w) => ({
      ...w,
      pool: w.pool.filter((t) => t !== tile),
      picked: [...w.picked, tile],
    }));
  }

  protected unpick(index: number, tile: Tile): void {
    this.update(index, (w) => ({
      ...w,
      picked: w.picked.filter((t) => t !== tile),
      pool: [...w.pool, tile].sort((a, b) => a.id - b.id),
    }));
  }

  private update(index: number, change: (word: Word) => Word): void {
    const words = this.words().map((w, i) => (i === index ? change(w) : w));
    this.words.set(words);
    this.draftChange.emit({
      selectedOptionIds: [],
      textAnswers: Object.fromEntries(
        words.map((w) => [w.optionId, w.picked.map((t) => t.letter).join('')]),
      ),
      complete: words.every((w) => w.pool.length === 0),
    });
  }
}
