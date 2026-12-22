import { Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { firstValueFrom, switchMap } from 'rxjs';
import type { MemeStatus } from '../../core/api/generated';
import { toApiProblem } from '../../core/api/problem';
import { CuratorApi } from '../../core/curator/curator-api';
import { FlagChips } from './flag-chips';

/** The Review Queue: Memes by status, and the form to submit new ones to the Pipeline. */
@Component({
  selector: 'app-curator-queue-page',
  imports: [FormsModule, RouterLink, TranslocoDirective, FlagChips],
  template: `
    <section *transloco="let t" class="space-y-6">
      <div class="flex flex-wrap items-end justify-between gap-4">
        <h1 class="font-display text-3xl font-extrabold">{{ t('curator.queueTitle') }}</h1>
        <div class="flex gap-2">
          <a
            routerLink="/curator/takedowns"
            class="btn-ghost text-sm"
            data-testid="nav-takedowns"
            >{{ t('curator.takedowns') }}</a
          >
          <a routerLink="/curator/content" class="btn-ghost text-sm">{{ t('curator.content') }}</a>
        </div>
      </div>

      <form class="card space-y-3" (ngSubmit)="submit()" data-testid="submit-meme">
        <h2 class="font-semibold">{{ t('curator.submitTitle') }}</h2>
        <div class="grid gap-3 sm:grid-cols-2">
          <input
            class="field"
            type="url"
            name="sourceUrl"
            [(ngModel)]="sourceUrl"
            [placeholder]="t('curator.sourceUrl')"
          />
          <input
            class="field"
            type="file"
            name="file"
            accept="image/png,image/jpeg,image/webp,image/gif"
            (change)="file = $any($event.target).files?.[0] ?? null"
            data-testid="meme-file"
          />
        </div>
        <input
          class="field"
          name="attribution"
          [(ngModel)]="attribution"
          [placeholder]="t('curator.attribution')"
          maxlength="500"
        />
        @if (error(); as code) {
          <p class="field-error" role="alert">{{ t('errors.' + code) }}</p>
        }
        <button type="submit" class="btn-primary" [disabled]="busy() || (!sourceUrl && !file)">
          {{ t('curator.submit') }}
        </button>
      </form>

      <div class="flex flex-wrap gap-2" role="tablist">
        @for (s of statuses; track s) {
          <button
            type="button"
            role="tab"
            class="rounded-lg border border-line px-3 py-1.5 text-sm"
            [class.bg-accent]="status() === s"
            [attr.aria-selected]="status() === s"
            (click)="status.set(s)"
          >
            {{ t('curator.status.' + s) }}
          </button>
        }
      </div>

      @if (memes(); as list) {
        <ul class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3" data-testid="meme-list">
          @for (meme of list; track meme.id) {
            <li>
              <a
                [routerLink]="['/curator/memes', meme.id]"
                class="card flex gap-3 p-3 transition hover:border-accent"
                data-testid="meme-item"
              >
                @if (meme.imageUrl) {
                  <img [src]="meme.imageUrl" alt="" class="h-20 w-20 rounded-lg object-cover" />
                } @else {
                  <div class="h-20 w-20 rounded-lg bg-paper"></div>
                }
                <div class="min-w-0 flex-1 space-y-1">
                  <p class="truncate text-sm font-medium">
                    {{ meme.attribution ?? meme.sourceUrl ?? t('curator.upload') }}
                  </p>
                  <p class="text-xs text-muted">
                    {{ t('curator.status.' + meme.status) }}
                    @if (meme.cefrLevel) {
                      · {{ meme.cefrLevel }}
                    }
                  </p>
                  <app-flag-chips [flags]="meme.flags" />
                </div>
              </a>
            </li>
          } @empty {
            <li class="text-muted">{{ t('curator.empty') }}</li>
          }
        </ul>
      }
    </section>
  `,
})
export class CuratorQueuePage {
  private readonly api = inject(CuratorApi);
  private readonly router = inject(Router);

  protected readonly statuses: MemeStatus[] = [
    'ReadyForReview',
    'Processing',
    'Failed',
    'Approved',
    'Rejected',
  ];
  protected readonly status = signal<MemeStatus>('ReadyForReview');
  protected readonly memes = toSignal(
    toObservable(this.status).pipe(switchMap((s) => this.api.memes(s))),
  );
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected sourceUrl = '';
  protected attribution = '';
  protected file: File | null = null;

  protected async submit(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const imageUrl = this.file ? (await firstValueFrom(this.api.upload(this.file))).url : null;
      const meme = await firstValueFrom(
        this.api.submit({
          sourceUrl: this.sourceUrl || null,
          imageUrl,
          attribution: this.attribution || null,
        }),
      );
      await this.router.navigate(['/curator/memes', meme.id]);
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    } finally {
      this.busy.set(false);
    }
  }
}
