import { Component, computed, inject, input, signal, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import {
  GameTask,
  LevelIntro,
  LevelRunProgress,
  SubmitAnswerResponse,
  TaskDelivery,
} from '../../core/api/models';
import { toApiProblem } from '../../core/api/problem';
import { GameApi } from '../../core/game/game-api';
import { ExplanationLanguageService } from '../../core/i18n/explanation-language';
import { Countdown } from './countdown';
import { AnagramTask } from './task/anagram-task';
import { AnswerDraft, EMPTY_DRAFT, toRequest } from './task/answer';
import { ChoiceTask } from './task/choice-task';
import { GapFillTask } from './task/gap-fill-task';
import { FreeAnswerTask } from './task/free-answer-task';
import { MatchingTask } from './task/matching-task';
import { ReportMeme } from './report-meme';

type Phase = 'loading' | 'intro' | 'task' | 'feedback' | 'completed' | 'error';

/**
 * Plays one Level: intro → task → feedback → … → completed.
 * The server owns all rules (attempts, timer, scoring); this page only renders its answers.
 */
@Component({
  selector: 'app-level-player-page',
  imports: [
    RouterLink,
    TranslocoDirective,
    Countdown,
    ChoiceTask,
    GapFillTask,
    AnagramTask,
    MatchingTask,
    FreeAnswerTask,
    ReportMeme,
  ],
  templateUrl: './level-player.page.html',
})
export class LevelPlayerPage implements OnInit {
  /** Route parameter. */
  readonly levelId = input.required<string>();

  private readonly api = inject(GameApi);
  protected readonly explain = inject(ExplanationLanguageService);

  protected readonly phase = signal<Phase>('loading');
  protected readonly intro = signal<LevelIntro | null>(null);
  protected readonly task = signal<GameTask | null>(null);
  protected readonly progress = signal<LevelRunProgress | null>(null);
  protected readonly result = signal<SubmitAnswerResponse | null>(null);
  protected readonly draft = signal<AnswerDraft>(EMPTY_DRAFT);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Epoch ms when the current attempt's visible timer ends; null without a time limit. */
  protected readonly deadline = signal<number | null>(null);

  protected readonly progressPercent = computed(() => {
    const p = this.progress();
    return p && p.totalTasks > 0 ? (p.completedTasks / p.totalTasks) * 100 : 0;
  });

  /** GapFill shows its sentence inline with the inputs, so the header is not repeated above. */
  protected readonly showHeader = computed(() => {
    const t = this.task();
    return !!t?.headerText && !(t.type === 'GapFill' && /_{3,}/.test(t.headerText));
  });

  protected readonly replayWaitSeconds = computed(() => {
    const at = this.intro()?.replayAvailableAt;
    return at ? Math.max(0, Math.ceil((Date.parse(at) - Date.now()) / 1000)) : 0;
  });

  async ngOnInit(): Promise<void> {
    await this.loadIntro();
  }

  /** Memes reported in this session: their image disappears right away, as it does for everyone else. */
  private readonly hiddenMemes = signal<ReadonlySet<string>>(new Set());

  protected isHidden(memeId: string | null | undefined): boolean {
    return !!memeId && this.hiddenMemes().has(memeId);
  }

  protected markHidden(memeId: string): void {
    this.hiddenMemes.update((ids) => new Set([...ids, memeId]));
  }

  /** Fallback label for a Meme Source without attribution text, e.g. "reddit.com". */
  protected sourceHost(url: string): string {
    try {
      return new URL(url).hostname.replace(/^www\./, '');
    } catch {
      return url;
    }
  }

  protected async begin(): Promise<void> {
    const intro = this.intro();
    await this.run(() =>
      intro?.status === 'Completed'
        ? this.api.replay(this.levelId())
        : this.api.start(this.levelId()),
    );
  }

  protected async continue(): Promise<void> {
    if (this.result()?.levelCompleted) {
      await this.finish();
      return;
    }

    // A wrong answer with attempts left gets a fresh attempt at the same task.
    await this.run(() => this.api.next(this.levelId()));
  }

  protected async submit(): Promise<void> {
    const task = this.task();
    if (!task || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await firstValueFrom(
        this.api.submit(task.id, {
          ...toRequest(task, this.draft()),
          explanationLanguage: this.explain.language(),
        }),
      );
      this.result.set(result);
      this.progress.set(result.progress);
      this.deadline.set(null);
      this.phase.set('feedback');
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    } finally {
      this.busy.set(false);
    }
  }

  /** "Erklär's auf Deutsch": re-explains a settled Task in place, without answering again. */
  protected async toggleGerman(inGerman: boolean): Promise<void> {
    this.explain.setInGerman(inGerman);
    const task = this.task();
    const result = this.result();
    if (!task || !result?.taskCompleted) {
      return;
    }

    try {
      const explained = await firstValueFrom(
        this.api.explanation(task.id, this.explain.language()),
      );
      this.result.set({
        ...result,
        explanationText: explained.explanationText,
        meme: explained.meme,
      });
    } catch {
      // The explanation stays in the previous language; nothing else depends on it.
    }
  }

  /** The visible timer ran out: send what is there; an incomplete answer becomes an empty one (a timeout). */
  protected async onExpired(): Promise<void> {
    if (!this.draft().complete) {
      this.draft.set(EMPTY_DRAFT);
    }
    await this.submit();
  }

  private async run(request: () => ReturnType<GameApi['start']>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.show(await firstValueFrom(request()));
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    } finally {
      this.busy.set(false);
    }
  }

  private show(delivery: TaskDelivery): void {
    this.progress.set(delivery.progress);
    this.result.set(null);
    this.draft.set(EMPTY_DRAFT);

    if (delivery.status === 'LevelCompleted' || !delivery.task) {
      void this.finish();
      return;
    }

    this.task.set(delivery.task);
    this.deadline.set(
      delivery.task.timeLimitSec ? Date.now() + delivery.task.timeLimitSec * 1000 : null,
    );
    this.phase.set('task');
  }

  private async finish(): Promise<void> {
    this.task.set(null);
    await this.loadIntro();
  }

  private async loadIntro(): Promise<void> {
    try {
      const intro = await firstValueFrom(this.api.intro(this.levelId()));
      this.intro.set(intro);
      this.phase.set(intro.status === 'Completed' && this.progress() ? 'completed' : 'intro');
    } catch (e) {
      this.error.set(toApiProblem(e).code);
      this.phase.set('error');
    }
  }
}
