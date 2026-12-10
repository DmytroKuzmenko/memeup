import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslocoService, TranslocoDirective } from '@jsverse/transloco';
import { LANGUAGES, LANGUAGE_NAMES, Language, saveLanguage } from '../core/i18n/languages';

@Component({
  selector: 'app-language-switcher',
  imports: [TranslocoDirective],
  template: `
    <label *transloco="let t" class="flex items-center gap-2 text-sm">
      <span class="sr-only">{{ t('shell.language') }}</span>
      <select
        class="rounded-lg border border-line bg-surface px-2 py-1.5"
        (change)="select($any($event.target).value)"
        data-testid="language-switcher"
      >
        @for (lang of languages; track lang) {
          <option [value]="lang" [selected]="lang === active()">{{ names[lang] }}</option>
        }
      </select>
    </label>
  `,
})
export class LanguageSwitcher {
  protected readonly transloco = inject(TranslocoService);
  protected readonly active = toSignal(this.transloco.langChanges$, {
    initialValue: this.transloco.getActiveLang(),
  });
  protected readonly languages = LANGUAGES;
  protected readonly names = LANGUAGE_NAMES;

  protected select(lang: Language): void {
    this.transloco.setActiveLang(lang);
    saveLanguage(lang);
  }
}
