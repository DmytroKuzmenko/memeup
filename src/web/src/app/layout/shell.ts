import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../core/auth/auth.service';
import { LanguageSwitcher } from './language-switcher';
import { Logo } from './logo';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslocoDirective, LanguageSwitcher, Logo],
  template: `
    <div *transloco="let t" class="flex min-h-dvh flex-col">
      <header class="sticky top-0 z-10 border-b border-line bg-paper/90 backdrop-blur">
        <nav class="mx-auto flex max-w-5xl items-center gap-4 px-4 py-3">
          <a routerLink="/" aria-label="MemeUp"><app-logo /></a>

          @if (auth.isSignedIn()) {
            <a routerLink="/themes" routerLinkActive="text-ink" class="text-muted hover:text-ink">{{
              t('shell.themes')
            }}</a>
            <a
              routerLink="/leaderboard"
              routerLinkActive="text-ink"
              class="text-muted hover:text-ink"
              >{{ t('shell.leaderboard') }}</a
            >
            @if (auth.isCurator()) {
              <a
                routerLink="/curator"
                routerLinkActive="text-ink"
                class="text-muted hover:text-ink"
                data-testid="nav-curator"
                >{{ t('shell.curator') }}</a
              >
            }
          }

          <div class="ml-auto flex items-center gap-3">
            <app-language-switcher />

            @if (auth.account(); as account) {
              @if (auth.isGuest()) {
                <a
                  routerLink="/register"
                  class="btn-primary px-3 py-1.5 text-sm"
                  data-testid="save-progress"
                >
                  {{ t('shell.saveProgress') }}
                </a>
              }
              <a
                routerLink="/account"
                class="hidden text-sm text-muted hover:text-ink sm:inline"
                data-testid="account-name"
                >{{ account.publicName }}</a
              >
              <button type="button" class="btn-ghost px-3 py-1.5 text-sm" (click)="signOut()">
                {{ t('shell.signOut') }}
              </button>
            }
          </div>
        </nav>
      </header>

      <main class="mx-auto w-full max-w-5xl flex-1 px-4 py-8">
        <router-outlet />
      </main>

      <footer class="border-t border-line py-6 text-center text-sm text-muted">
        @if (auth.isSignedIn()) {
          <a routerLink="/account" class="mr-4 hover:text-ink" data-testid="account-link">{{
            t('shell.account')
          }}</a>
        }
        <a routerLink="/impressum" class="mr-4 hover:text-ink" data-testid="impressum-link">{{
          t('shell.impressum')
        }}</a>
        <a routerLink="/datenschutz" class="mr-4 hover:text-ink" data-testid="privacy-link">{{
          t('shell.privacy')
        }}</a>
        <a href="https://github.com/DmytroKuzmenko/memeup" class="hover:text-ink">GitHub</a>
      </footer>
    </div>
  `,
})
export class Shell {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected async signOut(): Promise<void> {
    await this.auth.signOut();
    await this.router.navigateByUrl('/');
  }
}
