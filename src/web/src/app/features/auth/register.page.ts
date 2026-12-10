import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { catchError, of } from 'rxjs';
import { PasswordRequirements } from '../../core/api/models';
import { ApiProblem, toApiProblem } from '../../core/api/problem';
import { AuthService } from '../../core/auth/auth.service';

/**
 * Registration. A signed-in Guest completes registration instead, keeping all progress.
 */
@Component({
  selector: 'app-register-page',
  imports: [ReactiveFormsModule, TranslocoDirective],
  template: `
    <section *transloco="let t" class="mx-auto max-w-sm">
      <h1 class="font-display text-3xl font-extrabold">
        {{ t(auth.isGuest() ? 'register.saveTitle' : 'register.title') }}
      </h1>
      @if (auth.isGuest()) {
        <p class="mt-2 text-muted">{{ t('register.saveHint') }}</p>
      }

      <form class="card mt-6 space-y-4" [formGroup]="form" (ngSubmit)="submit()">
        <label class="block">
          <span class="mb-1 block text-sm font-medium">{{ t('fields.displayName') }}</span>
          <input
            class="field"
            formControlName="displayName"
            autocomplete="nickname"
            maxlength="64"
          />
          <span class="mt-1 block text-xs text-muted">{{ t('register.displayNameHint') }}</span>
        </label>
        <label class="block">
          <span class="mb-1 block text-sm font-medium">{{ t('fields.email') }}</span>
          <input class="field" type="email" formControlName="email" autocomplete="email" required />
          @for (code of fieldErrors()['email'] ?? []; track code) {
            <span class="field-error block">{{ t('validation.' + code) }}</span>
          }
        </label>
        <label class="block">
          <span class="mb-1 block text-sm font-medium">{{ t('fields.password') }}</span>
          <input
            class="field"
            type="password"
            formControlName="password"
            autocomplete="new-password"
            required
          />
          @if (requirements(); as r) {
            <span class="mt-1 block text-xs text-muted" data-testid="password-requirements">
              {{ t('register.minLength', { count: r.minLength }) }}
            </span>
          }
          @for (code of fieldErrors()['password'] ?? []; track code) {
            <span class="field-error block">{{ t('validation.' + code) }}</span>
          }
        </label>

        @if (generalError(); as code) {
          <p class="field-error" role="alert">{{ t('errors.' + code) }}</p>
        }

        <button type="submit" class="btn-primary w-full" [disabled]="form.invalid || busy()">
          {{ t(auth.isGuest() ? 'register.saveSubmit' : 'register.submit') }}
        </button>
      </form>
    </section>
  `,
})
export class RegisterPage {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly busy = signal(false);
  private readonly problem = signal<ApiProblem | null>(null);

  protected readonly fieldErrors = computed(() => this.problem()?.fieldErrors ?? {});
  protected readonly generalError = computed(() => {
    const p = this.problem();
    return p && p.code !== 'validation' ? p.code : null;
  });

  /** Shown before the first submit; the form still works if this request fails. */
  protected readonly requirements = toSignal(
    inject(HttpClient)
      .get<PasswordRequirements>('/api/auth/password-requirements')
      .pipe(catchError(() => of(null))),
  );

  protected readonly form = inject(FormBuilder).nonNullable.group({
    displayName: [''],
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    const { email, password, displayName } = this.form.getRawValue();
    const name = displayName.trim() || null;
    try {
      await (this.auth.isGuest()
        ? this.auth.completeRegistration(email, password, name)
        : this.auth.register(email, password, name));
      await this.router.navigateByUrl('/themes');
    } catch (e) {
      this.problem.set(toApiProblem(e));
    } finally {
      this.busy.set(false);
    }
  }
}
