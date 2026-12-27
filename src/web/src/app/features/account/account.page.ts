import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { ApiProblem, toApiProblem } from '../../core/api/problem';
import { AuthService } from '../../core/auth/auth.service';

/** The Learner's own account: who is signed in, and deleting it with all data. */
@Component({
  selector: 'app-account-page',
  imports: [ReactiveFormsModule, RouterLink, TranslocoDirective],
  template: `
    <section *transloco="let t" class="mx-auto max-w-lg">
      @if (deleted()) {
        <h1 class="font-display text-3xl font-extrabold" data-testid="account-deleted">
          {{ t('account.deletedTitle') }}
        </h1>
        <p class="mt-2 text-muted">{{ t('account.deletedText') }}</p>
        <a routerLink="/" class="btn-primary mt-6 inline-block">{{ t('account.toStart') }}</a>
      } @else if (auth.account(); as account) {
        <h1 class="font-display text-3xl font-extrabold">{{ t('account.title') }}</h1>
        <p class="mt-2">{{ account.publicName }}</p>
        <p class="text-muted">{{ account.email ?? t('account.guest') }}</p>

        <div class="card mt-6">
          <h2 class="font-display text-xl font-bold">{{ t('account.deleteTitle') }}</h2>
          @if (auth.isCurator()) {
            <p class="mt-2 text-muted">{{ t('errors.curator-account') }}</p>
          } @else {
            <p class="mt-2 text-muted">{{ t('account.deleteHint') }}</p>
            <p class="mt-2 text-muted">{{ t('account.deleteReports') }}</p>

            <form class="mt-4 space-y-4" [formGroup]="form" (ngSubmit)="submit()">
              @if (!auth.isGuest()) {
                <label class="block">
                  <span class="mb-1 block text-sm font-medium">{{ t('fields.password') }}</span>
                  <input
                    class="field"
                    type="password"
                    formControlName="password"
                    autocomplete="current-password"
                    data-testid="delete-password"
                  />
                  @for (code of fieldErrors()['password'] ?? []; track code) {
                    <span class="field-error block" role="alert">{{
                      t('validation.' + code)
                    }}</span>
                  }
                </label>
              }
              <label class="flex items-start gap-2">
                <input
                  type="checkbox"
                  class="mt-1"
                  formControlName="confirm"
                  data-testid="delete-confirm"
                />
                <span>{{ t('account.deleteConfirm') }}</span>
              </label>

              @if (generalError(); as code) {
                <p class="field-error" role="alert">{{ t('errors.' + code) }}</p>
              }

              <button
                type="submit"
                class="btn border border-danger text-danger"
                [disabled]="!ready() || busy()"
                data-testid="delete-account"
              >
                {{ t('account.deleteSubmit') }}
              </button>
            </form>
          }
        </div>
      }
    </section>
  `,
})
export class AccountPage {
  protected readonly auth = inject(AuthService);
  protected readonly busy = signal(false);
  protected readonly deleted = signal(false);
  private readonly problem = signal<ApiProblem | null>(null);

  protected readonly fieldErrors = computed(() => this.problem()?.fieldErrors ?? {});
  protected readonly generalError = computed(() => {
    const p = this.problem();
    return p && p.code !== 'validation' ? p.code : null;
  });

  protected readonly form = inject(FormBuilder).nonNullable.group({
    password: [''],
    confirm: [false, Validators.requiredTrue],
  });

  protected ready(): boolean {
    return this.form.valid && (this.auth.isGuest() || this.form.controls.password.value !== '');
  }

  protected async submit(): Promise<void> {
    if (!this.ready() || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.auth.deleteAccount(this.form.controls.password.value || null);
      this.deleted.set(true);
    } catch (e) {
      this.problem.set(toApiProblem(e));
    } finally {
      this.busy.set(false);
    }
  }
}
