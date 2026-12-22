import { Component, computed, inject, signal, OnInit } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import type { TakedownDecision, TakedownDto } from '../../core/api/generated';
import { toApiProblem } from '../../core/api/problem';
import { CuratorApi } from '../../core/curator/curator-api';
import { CuratorImage } from './curator-image';

interface MemeReports {
  memeId: string;
  attribution: string | null;
  sourceUrl: string | null;
  reports: TakedownDto[];
}

/** Open Takedown Requests, one card per Meme: restore it or remove it for good. */
@Component({
  selector: 'app-curator-takedowns-page',
  imports: [DatePipe, FormsModule, RouterLink, TranslocoDirective, CuratorImage],
  template: `
    <section *transloco="let t" class="space-y-6">
      <a routerLink="/curator" class="text-sm text-muted hover:text-ink"
        >← {{ t('curator.queueTitle') }}</a
      >
      <h1 class="font-display text-3xl font-extrabold">{{ t('curator.takedowns') }}</h1>

      @if (error()) {
        <p class="field-error">{{ t('errors.' + error()) }}</p>
      }

      @for (group of groups(); track group.memeId) {
        <article
          class="card grid gap-4 sm:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]"
          data-testid="takedown"
        >
          <div class="space-y-2">
            <app-curator-image [memeId]="group.memeId" />
            <p class="text-xs text-muted">
              {{ group.attribution }}
              @if (group.sourceUrl) {
                ·
                <a
                  [href]="group.sourceUrl"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="underline"
                  >{{ t('game.source') }}</a
                >
              }
              ·
              <a [routerLink]="['/curator/memes', group.memeId]" class="underline">{{
                t('curator.open')
              }}</a>
            </p>
          </div>
          <div class="space-y-3">
            <ul class="space-y-2 text-sm">
              @for (r of group.reports; track r.id) {
                <li class="rounded-lg bg-paper p-2">
                  <span class="font-semibold">{{ t('game.reportReason.' + r.reason) }}</span>
                  <span class="text-muted"> · {{ r.createdAt | date: 'short' }}</span>
                  @if (r.message) {
                    <p>{{ r.message }}</p>
                  }
                  @if (r.contact) {
                    <p class="text-xs text-muted">{{ t('curator.contact') }}: {{ r.contact }}</p>
                  }
                </li>
              }
            </ul>
            <input
              class="field"
              [placeholder]="t('curator.decisionNote')"
              [(ngModel)]="notes[group.memeId]"
              maxlength="1000"
            />
            <div class="flex flex-wrap gap-2">
              <button
                type="button"
                class="btn-ghost"
                [disabled]="busy()"
                (click)="resolve(group.memeId, 'Restore')"
                data-testid="takedown-restore"
              >
                {{ t('curator.restore') }}
              </button>
              <button
                type="button"
                class="btn-primary"
                [disabled]="busy()"
                (click)="resolve(group.memeId, 'Remove')"
                data-testid="takedown-remove"
              >
                {{ t('curator.remove') }}
              </button>
            </div>
          </div>
        </article>
      } @empty {
        <p class="text-muted" data-testid="takedowns-empty">{{ t('curator.takedownsEmpty') }}</p>
      }
    </section>
  `,
})
export class CuratorTakedownsPage implements OnInit {
  private readonly api = inject(CuratorApi);

  private readonly takedowns = signal<TakedownDto[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notes: Record<string, string> = {};

  protected readonly groups = computed<MemeReports[]>(() => {
    const byMeme = new Map<string, MemeReports>();
    for (const r of this.takedowns()) {
      const group = byMeme.get(r.memeId) ?? {
        memeId: r.memeId,
        attribution: r.attribution ?? null,
        sourceUrl: r.sourceUrl ?? null,
        reports: [],
      };
      group.reports.push(r);
      byMeme.set(r.memeId, group);
    }
    return [...byMeme.values()];
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async resolve(memeId: string, decision: TakedownDecision): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(
        this.api.resolveTakedown(memeId, { decision, note: this.notes[memeId]?.trim() || null }),
      );
      await this.load();
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    } finally {
      this.busy.set(false);
    }
  }

  private async load(): Promise<void> {
    this.takedowns.set(await firstValueFrom(this.api.takedowns()));
  }
}
