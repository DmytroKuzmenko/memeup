import { HttpClient } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslocoDirective } from '@jsverse/transloco';
import { ThemeSummary } from '../../core/api/models';

/** Theme overview. The full game UI (levels, task player) arrives with #52. */
@Component({
  selector: 'app-themes-page',
  imports: [TranslocoDirective],
  template: `
    <section *transloco="let t">
      <h1 class="font-display text-3xl font-extrabold">{{ t('themes.title') }}</h1>

      @if (themes(); as list) {
        <ul class="mt-6 grid gap-4 sm:grid-cols-2" data-testid="themes">
          @for (theme of list; track theme.id) {
            <li class="card">
              <h2 class="font-display text-xl font-bold">{{ theme.name }}</h2>
              <p class="mt-1 text-sm text-muted">
                {{
                  t('themes.progress', { done: theme.levelsCompleted, total: theme.totalLevels })
                }}
                · {{ theme.score }}/{{ theme.maxScore }}
              </p>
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
  protected readonly themes = toSignal(inject(HttpClient).get<ThemeSummary[]>('/api/game/themes'));
}
