import { Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { TranslocoDirective } from '@jsverse/transloco';
import { switchMap } from 'rxjs';
import { LeaderboardPeriod } from '../../core/api/models';
import { GameApi } from '../../core/game/game-api';

@Component({
  selector: 'app-leaderboard-page',
  imports: [TranslocoDirective],
  template: `
    <section *transloco="let t" class="mx-auto max-w-2xl">
      <h1 class="font-display text-3xl font-extrabold">{{ t('shell.leaderboard') }}</h1>

      <div class="mt-4 inline-flex rounded-xl border border-line bg-surface p-1" role="tablist">
        @for (p of periods; track p) {
          <button
            type="button"
            role="tab"
            class="rounded-lg px-3 py-1.5 text-sm font-medium"
            [class.bg-accent]="period() === p"
            [class.text-accent-ink]="period() === p"
            [attr.aria-selected]="period() === p"
            (click)="period.set(p)"
          >
            {{ t('leaderboard.' + p) }}
          </button>
        }
      </div>

      @if (entries(); as list) {
        <ol
          class="mt-6 divide-y divide-line overflow-hidden rounded-2xl border border-line bg-surface"
          data-testid="leaderboard"
        >
          @for (entry of list; track entry.rank) {
            <li class="flex items-center gap-4 px-4 py-3" [class.bg-accent/20]="entry.isMe">
              <span class="w-8 text-right font-mono tabular-nums text-muted">{{ entry.rank }}</span>
              <span class="flex-1 font-medium">
                {{ entry.name }}
                @if (entry.isMe) {
                  <span class="ml-1 text-sm text-muted">({{ t('leaderboard.you') }})</span>
                }
              </span>
              <span class="font-mono font-semibold tabular-nums">{{ entry.score }}</span>
            </li>
          } @empty {
            <li class="px-4 py-6 text-center text-muted">{{ t('leaderboard.empty') }}</li>
          }
        </ol>
      }
    </section>
  `,
})
export class LeaderboardPage {
  private readonly api = inject(GameApi);
  protected readonly periods: LeaderboardPeriod[] = ['AllTime', 'ThisMonth', 'ThisWeek'];
  protected readonly period = signal<LeaderboardPeriod>('AllTime');
  protected readonly entries = toSignal(
    toObservable(this.period).pipe(switchMap((p) => this.api.leaderboard(p))),
  );
}
