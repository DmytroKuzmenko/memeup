import { Component, DestroyRef, computed, inject, input, signal, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import type {
  GeneratedTask,
  LevelDto,
  MemeCard,
  MemeDetailDto,
  PipelineStepDto,
  ThemeDto,
} from '../../core/api/generated';
import { ApiProblem, toApiProblem } from '../../core/api/problem';
import { CuratorApi } from '../../core/curator/curator-api';
import { FlagChips } from './flag-chips';

/** A draft Task as edited here: the API shape plus whether to keep it on approval. */
export interface EditableTask extends GeneratedTask {
  include: boolean;
}

const POLL_MS = 2000;

/**
 * Reviewing one Meme: what the Pipeline did (steps, flags, critic notes), the Meme Card and draft Tasks to correct,
 * and the decision (approve into a Level, reject, retry).
 */
@Component({
  selector: 'app-meme-review-page',
  imports: [FormsModule, RouterLink, TranslocoDirective, FlagChips],
  templateUrl: './meme-review.page.html',
})
export class MemeReviewPage implements OnInit {
  /** Route parameter. */
  readonly memeId = input.required<string>();

  private readonly api = inject(CuratorApi);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly meme = signal<MemeDetailDto | null>(null);
  protected readonly card = signal<MemeCard | null>(null);
  protected readonly tasks = signal<EditableTask[]>([]);
  protected readonly problem = signal<ApiProblem | null>(null);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly language = signal<'en' | 'uk' | 'de'>('en');

  protected readonly themes = signal<ThemeDto[]>([]);
  protected readonly levels = signal<LevelDto[]>([]);
  protected themeId = '';
  protected levelId = '';
  protected newLevelName = '';
  protected publish = true;
  protected rejectNote = '';
  protected sourceUrl = '';
  protected attribution = '';
  protected useFallback = false;
  protected fallbackCaption = '';
  protected readonly fallbackNote = signal<string | null>(null);

  protected readonly editable = computed(() => this.meme()?.status === 'ReadyForReview');
  protected readonly selectedCount = computed(() => this.tasks().filter((t) => t.include).length);

  async ngOnInit(): Promise<void> {
    await this.load();
    const timer = setInterval(() => {
      if (this.meme()?.status === 'Processing') {
        void this.load(false);
      }
    }, POLL_MS);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  protected duration(step: PipelineStepDto): string {
    if (!step.finishedAt) {
      return '…';
    }
    const ms = Date.parse(step.finishedAt) - Date.parse(step.startedAt);
    return ms < 1000 ? `${ms} ms` : `${(ms / 1000).toFixed(1)} s`;
  }

  protected fieldErrors(field: string): string[] {
    return this.problem()?.fieldErrors[field] ?? [];
  }

  protected async saveDraft(): Promise<void> {
    const meme = this.meme();
    if (!meme) return;
    await this.act(async () => {
      const updated = await firstValueFrom(
        this.api.saveDraft(meme.id, {
          card: this.card()!,
          draftTasks: this.tasks().map(strip),
          version: meme.version,
          sourceUrl: this.sourceUrl.trim() || null,
          attribution: this.attribution.trim() || null,
          useFallbackIllustration: this.useFallback,
        }),
      );
      this.apply(updated);
      this.saved.set(true);
    });
  }

  /** Draws a Fallback Illustration and selects it; unsaved edits to the card and tasks are kept. */
  protected async createFallback(): Promise<void> {
    const meme = this.meme();
    if (!meme) return;
    await this.act(async () => {
      const result = await firstValueFrom(
        this.api.createFallback(meme.id, { caption: this.fallbackCaption.trim() || null }),
      );
      this.fallbackNote.set(result.summary);
      await this.load(false);
      this.useFallback = true;
    });
  }

  protected async chooseTheme(themeId: string): Promise<void> {
    this.themeId = themeId;
    this.levelId = '';
    this.levels.set(themeId ? await firstValueFrom(this.api.levels(themeId)) : []);
  }

  protected async approve(): Promise<void> {
    const meme = this.meme();
    if (!meme) return;
    await this.act(async () => {
      let levelId = this.levelId;
      if (!levelId && this.newLevelName.trim()) {
        const level = await firstValueFrom(
          this.api.createLevel(this.themeId, {
            name: this.newLevelName.trim(),
            imageUrl: null,
            headerText: null,
            timeLimitSec: null,
            status: 'Draft',
            version: 0,
          }),
        );
        levelId = level.id;
      }
      const indexes = this.tasks().flatMap((t, i) => (t.include ? [i] : []));
      await firstValueFrom(
        this.api.approve(meme.id, {
          levelId,
          taskIndexes: indexes,
          publish: this.publish,
          version: meme.version,
        }),
      );
      await this.load();
    });
  }

  protected async reject(): Promise<void> {
    const meme = this.meme();
    if (!meme) return;
    await this.act(async () =>
      this.apply(
        await firstValueFrom(this.api.reject(meme.id, this.rejectNote || null, meme.version)),
      ),
    );
  }

  protected async retry(): Promise<void> {
    const meme = this.meme();
    if (!meme) return;
    await this.act(async () => {
      await firstValueFrom(this.api.retry(meme.id));
      await this.load();
    });
  }

  private async load(resetDraft = true): Promise<void> {
    const meme = await firstValueFrom(this.api.meme(this.memeId()));
    const wasProcessing = this.meme()?.status === 'Processing';
    this.meme.set(meme);
    if (resetDraft || (wasProcessing && meme.status !== 'Processing')) {
      this.apply(meme);
    }
    if (meme.status === 'ReadyForReview' && this.themes().length === 0) {
      this.themes.set(await firstValueFrom(this.api.themes()));
    }
  }

  private apply(meme: MemeDetailDto): void {
    this.meme.set(meme);
    this.card.set(meme.card ? structuredClone(meme.card) : null);
    this.sourceUrl = meme.sourceUrl ?? '';
    this.useFallback = meme.useFallbackIllustration;
    this.attribution = meme.attribution ?? '';
    this.tasks.set((meme.draftTasks ?? []).map((t) => ({ ...structuredClone(t), include: true })));
  }

  private async act(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.problem.set(null);
    this.saved.set(false);
    try {
      await action();
    } catch (e) {
      this.problem.set(toApiProblem(e));
    } finally {
      this.busy.set(false);
    }
  }
}

function strip({ include: _, ...task }: EditableTask): GeneratedTask {
  return task;
}
