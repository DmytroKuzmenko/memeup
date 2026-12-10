import { Component, computed, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { switchMap } from 'rxjs';
import { GameApi } from '../../core/game/game-api';

@Component({
  selector: 'app-levels-page',
  imports: [RouterLink, TranslocoDirective],
  template: `
    <section *transloco="let t">
      <a routerLink="/themes" class="text-sm text-muted hover:text-ink"
        >← {{ t('game.backToThemes') }}</a
      >
      <h1 class="mt-2 font-display text-3xl font-extrabold">
        {{ themeName() ?? t('themes.title') }}
      </h1>

      @if (levels(); as list) {
        <ol class="mt-6 space-y-3" data-testid="levels">
          @for (level of list; track level.id; let i = $index) {
            <li>
              @if (level.status === 'Locked') {
                <div
                  class="card flex items-center gap-4 opacity-60"
                  data-testid="level-card"
                  data-status="Locked"
                >
                  <span class="text-2xl" aria-hidden="true">🔒</span>
                  <div>
                    <p class="font-semibold">{{ i + 1 }}. {{ level.name }}</p>
                    <p class="text-sm text-muted">{{ t('game.locked') }}</p>
                  </div>
                </div>
              } @else {
                <a
                  [routerLink]="['/levels', level.id]"
                  class="card flex items-center gap-4 transition hover:border-accent"
                  data-testid="level-card"
                  [attr.data-status]="level.status"
                >
                  <span class="text-2xl" aria-hidden="true">{{
                    level.status === 'Completed' ? '✅' : '▶️'
                  }}</span>
                  <div class="flex-1">
                    <p class="font-semibold">{{ i + 1 }}. {{ level.name }}</p>
                    <p class="text-sm text-muted">
                      {{ t('game.status.' + level.status) }} · {{ level.score }}/{{
                        level.maxScore
                      }}
                    </p>
                  </div>
                </a>
              }
            </li>
          } @empty {
            <li class="text-muted">{{ t('game.noLevels') }}</li>
          }
        </ol>
      } @else {
        <p class="mt-6 text-muted">{{ t('common.loading') }}</p>
      }
    </section>
  `,
})
export class LevelsPage {
  /** Route parameter. */
  readonly themeId = input.required<string>();

  private readonly api = inject(GameApi);
  protected readonly levels = toSignal(
    toObservable(this.themeId).pipe(switchMap((id) => this.api.levels(id))),
  );
  private readonly themes = toSignal(this.api.themes());
  protected readonly themeName = computed(
    () => this.themes()?.find((t) => t.id === this.themeId())?.name,
  );
}
