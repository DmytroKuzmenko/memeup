import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../../core/auth/auth.service';
import { toApiProblem } from '../../core/api/problem';

@Component({
  selector: 'app-welcome-page',
  imports: [RouterLink, TranslocoDirective],
  template: `
    <section *transloco="let t" class="mx-auto max-w-2xl py-10 text-center">
      <p
        class="mb-4 inline-block rounded-full bg-accent px-3 py-1 text-sm font-semibold text-accent-ink"
      >
        {{ t('welcome.badge') }}
      </p>
      <h1 class="font-display text-4xl font-extrabold tracking-tight sm:text-5xl">
        {{ t('welcome.title') }}
      </h1>
      <p class="mt-4 text-lg text-muted">{{ t('welcome.subtitle') }}</p>

      <div class="mt-8 flex flex-col justify-center gap-3 sm:flex-row">
        <button
          type="button"
          class="btn-primary"
          [disabled]="busy()"
          (click)="continueAsGuest()"
          data-testid="continue-as-guest"
        >
          {{ t('welcome.continueAsGuest') }}
        </button>
        <a routerLink="/sign-in" class="btn-ghost">{{ t('welcome.signIn') }}</a>
      </div>

      @if (error(); as code) {
        <p class="field-error mt-4" role="alert">{{ t('errors.' + code) }}</p>
      }
    </section>
  `,
})
export class WelcomePage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async continueAsGuest(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.auth.continueAsGuest();
      await this.router.navigateByUrl('/themes');
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    } finally {
      this.busy.set(false);
    }
  }
}
