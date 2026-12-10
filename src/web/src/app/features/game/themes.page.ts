import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { GameApi } from '../../core/game/game-api';

@Component({
  selector: 'app-themes-page',
  imports: [RouterLink, TranslocoDirective],
  template: `
    <section *transloco="let t">
      <h1 class="font-display text-3xl font-extrabold">{{ t('themes.title') }}</h1>

      @if (themes(); as list) {
        <ul class="mt-6 grid gap-4 sm:grid-cols-2" data-testid="themes">
          @for (theme of list; track theme.id) {
            <li>
              <a
                [routerLink]="['/themes', theme.id]"
                class="card block transition hover:border-accent"
                data-testid="theme-card"
              >
                <div class="flex items-start justify-between gap-3">
                  <h2 class="font-display text-xl font-bold">{{ theme.name }}</h2>
                  @if (theme.isCompleted) {
                    <span aria-label="✓">✅</span>
                  }
                </div>
                <p class="mt-1 text-sm text-muted">
                  {{
                    t('themes.progress', { done: theme.levelsCompleted, total: theme.totalLevels })
                  }}
                  · {{ theme.score }}/{{ theme.maxScore }}
                </p>
              </a>
            </li>
          } @empty {
            <li class="text-muted">{{ t('themes.empty') }}</li>
          }
        </ul>
      } @else {
        <p class="mt-6 text-muted">{{ t('common.loading') }}</p>
      }
    </section>
  `,
})
export class ThemesPage {
  protected readonly themes = toSignal(inject(GameApi).themes());
}
