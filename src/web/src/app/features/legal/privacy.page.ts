import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { isLanguage } from '../../core/i18n/languages';
import { loadLegalInfo } from './legal-info';
import { OperatorDetails } from './operator-details';
import { privacyText } from './privacy-text';

@Component({
  selector: 'app-privacy-page',
  imports: [TranslocoDirective, OperatorDetails],
  template: `
    <article *transloco="let t" class="mx-auto max-w-2xl">
      <h1 class="font-display text-3xl font-extrabold">{{ t('legal.privacyTitle') }}</h1>
      @if (language() !== 'de') {
        <p class="mt-2 text-sm text-muted">{{ t('legal.translation') }}</p>
      }

      <h2 class="mt-6 font-display text-xl font-bold">{{ t('legal.operator') }}</h2>
      @if (legal.info(); as info) {
        <app-operator-details class="mt-2" [info]="info" />
      } @else if (legal.failed()) {
        <p class="field-error mt-2" role="alert">{{ t('legal.loadFailed') }}</p>
      }

      @for (section of sections(); track section.id) {
        <section [attr.data-testid]="'privacy-' + section.id">
          <h2 class="mt-8 font-display text-xl font-bold">{{ section.title }}</h2>
          @for (paragraph of section.paragraphs; track $index) {
            <p class="mt-2">{{ paragraph }}</p>
          }
        </section>
      }
    </article>
  `,
})
export class PrivacyPage {
  protected readonly legal = loadLegalInfo();

  private readonly transloco = inject(TranslocoService);
  private readonly activeLang = toSignal(this.transloco.langChanges$, {
    initialValue: this.transloco.getActiveLang(),
  });
  protected readonly language = computed(() => {
    const active = this.activeLang();
    return isLanguage(active) ? active : 'en';
  });
  protected readonly sections = computed(() => privacyText(this.language(), this.legal.info()));
}
