import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../../core/auth/auth.service';
import { toApiProblem } from '../../core/api/problem';

@Component({
  selector: 'app-sign-in-page',
  imports: [ReactiveFormsModule, RouterLink, TranslocoDirective],
  template: `
    <section *transloco="let t" class="mx-auto max-w-sm">
      <h1 class="font-display text-3xl font-extrabold">{{ t('signIn.title') }}</h1>

      <form class="card mt-6 space-y-4" [formGroup]="form" (ngSubmit)="submit()">
        <label class="block">
          <span class="mb-1 block text-sm font-medium">{{ t('fields.email') }}</span>
          <input class="field" type="email" formControlName="email" autocomplete="email" required />
        </label>
        <label class="block">
          <span class="mb-1 block text-sm font-medium">{{ t('fields.password') }}</span>
          <input
            class="field"
            type="password"
            formControlName="password"
            autocomplete="current-password"
            required
          />
        </label>

        @if (error(); as code) {
          <p class="field-error" role="alert">{{ t('errors.' + code) }}</p>
        }

        <button type="submit" class="btn-primary w-full" [disabled]="form.invalid || busy()">
          {{ t('signIn.submit') }}
        </button>
      </form>

      <p class="mt-4 text-center text-sm text-muted">
        {{ t('signIn.noAccount') }}
        <a routerLink="/register" class="font-semibold text-ink underline">{{
          t('signIn.register')
        }}</a>
      </p>
    </section>
  `,
})
export class SignInPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();
    try {
      await this.auth.signIn(email, password);
      await this.router.navigateByUrl('/themes');
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    } finally {
      this.busy.set(false);
    }
  }
}
