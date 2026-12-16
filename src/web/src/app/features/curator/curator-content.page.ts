import { Component, inject, signal, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import type { LevelDto, ThemeDto } from '../../core/api/generated';
import { toApiProblem } from '../../core/api/problem';
import { CuratorApi } from '../../core/curator/curator-api';

/** Themes and their Levels: create, publish and unpublish (Tasks arrive through the Review Queue). */
@Component({
  selector: 'app-curator-content-page',
  imports: [FormsModule, RouterLink, TranslocoDirective],
  template: `
    <section *transloco="let t" class="space-y-6">
      <a routerLink="/curator" class="text-sm text-muted hover:text-ink"
        >← {{ t('curator.queueTitle') }}</a
      >
      <h1 class="font-display text-3xl font-extrabold">{{ t('curator.content') }}</h1>

      <form class="card flex flex-col gap-2 sm:flex-row" (ngSubmit)="createTheme()">
        <input
          class="field"
          name="themeName"
          [(ngModel)]="themeName"
          [placeholder]="t('curator.newThemeName')"
          data-testid="new-theme-name"
        />
        <button type="submit" class="btn-primary" [disabled]="!themeName.trim()">
          {{ t('curator.addTheme') }}
        </button>
      </form>

      @if (error(); as code) {
        <p class="field-error" role="alert">{{ t('errors.' + code) }}</p>
      }

      <ul class="space-y-4" data-testid="content-themes">
        @for (theme of themes(); track theme.id) {
          <li class="card space-y-3">
            <div class="flex flex-wrap items-center gap-3">
              <h2 class="font-display text-xl font-bold">{{ theme.name }}</h2>
              <button
                type="button"
                class="ml-auto rounded-full px-3 py-1 text-xs font-semibold"
                [class.bg-success]="theme.status === 'Published'"
                [class.text-surface]="theme.status === 'Published'"
                [class.bg-paper]="theme.status !== 'Published'"
                (click)="toggleTheme(theme)"
              >
                {{ t('curator.publish.' + theme.status) }}
              </button>
            </div>
            <ul class="space-y-1 text-sm">
              @for (level of levels()[theme.id] ?? []; track level.id) {
                <li class="flex items-center gap-3">
                  <span class="flex-1"
                    >{{ level.name }}
                    <span class="text-muted"
                      >·
                      {{
                        t('curator.levelTasks', {
                          published: level.publishedTaskCount,
                          total: level.taskCount,
                        })
                      }}</span
                    ></span
                  >
                  <button
                    type="button"
                    class="rounded-full px-3 py-0.5 text-xs"
                    [class.bg-success]="level.status === 'Published'"
                    [class.text-surface]="level.status === 'Published'"
                    [class.bg-paper]="level.status !== 'Published'"
                    (click)="toggleLevel(theme.id, level)"
                  >
                    {{ t('curator.publish.' + level.status) }}
                  </button>
                </li>
              }
            </ul>
            <form class="flex gap-2" (ngSubmit)="createLevel(theme.id)">
              <input
                class="field"
                [name]="'level-' + theme.id"
                [(ngModel)]="levelNames[theme.id]"
                [placeholder]="t('curator.newLevelName')"
              />
              <button
                type="submit"
                class="btn-ghost text-sm"
                [disabled]="!levelNames[theme.id]?.trim()"
              >
                {{ t('curator.addLevel') }}
              </button>
            </form>
          </li>
        }
      </ul>
    </section>
  `,
})
export class CuratorContentPage implements OnInit {
  private readonly api = inject(CuratorApi);
  protected readonly themes = signal<ThemeDto[]>([]);
  protected readonly levels = signal<Record<string, LevelDto[]>>({});
  protected readonly error = signal<string | null>(null);
  protected themeName = '';
  protected levelNames: Record<string, string> = {};

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  protected async createTheme(): Promise<void> {
    await this.run(() =>
      firstValueFrom(
        this.api.createTheme({
          name: this.themeName.trim(),
          imageUrl: null,
          status: 'Draft',
          version: 0,
        }),
      ),
    );
    this.themeName = '';
  }

  protected async createLevel(themeId: string): Promise<void> {
    const name = this.levelNames[themeId]?.trim();
    if (!name) return;
    await this.run(() =>
      firstValueFrom(
        this.api.createLevel(themeId, {
          name,
          imageUrl: null,
          headerText: null,
          timeLimitSec: null,
          status: 'Draft',
          version: 0,
        }),
      ),
    );
    this.levelNames[themeId] = '';
  }

  protected toggleTheme(theme: ThemeDto): Promise<void> {
    return this.run(() =>
      firstValueFrom(
        this.api.updateTheme(theme.id, {
          name: theme.name,
          imageUrl: theme.imageUrl,
          status: theme.status === 'Published' ? 'Draft' : 'Published',
          version: theme.version,
        }),
      ),
    );
  }

  protected toggleLevel(themeId: string, level: LevelDto): Promise<void> {
    return this.run(() =>
      firstValueFrom(
        this.api.updateLevel(level.id, {
          name: level.name,
          imageUrl: level.imageUrl,
          headerText: level.headerText,
          timeLimitSec: level.timeLimitSec,
          status: level.status === 'Published' ? 'Draft' : 'Published',
          version: level.version,
        }),
      ),
    );
  }

  private async run(action: () => Promise<unknown>): Promise<void> {
    this.error.set(null);
    try {
      await action();
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    }
    await this.reload();
  }

  private async reload(): Promise<void> {
    const themes = await firstValueFrom(this.api.themes());
    const entries = await Promise.all(
      themes.map(async (t) => [t.id, await firstValueFrom(this.api.levels(t.id))] as const),
    );
    this.themes.set(themes);
    this.levels.set(Object.fromEntries(entries));
  }
}
