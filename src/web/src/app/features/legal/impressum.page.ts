import { Component } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { loadLegalInfo } from './legal-info';
import { OperatorDetails } from './operator-details';

@Component({
  selector: 'app-impressum-page',
  imports: [TranslocoDirective, OperatorDetails],
  template: `
    <section *transloco="let t" class="mx-auto max-w-2xl">
      <h1 class="font-display text-3xl font-extrabold">{{ t('legal.impressumTitle') }}</h1>
      <h2 class="mt-6 font-display text-xl font-bold">{{ t('legal.operator') }}</h2>
      @if (legal.info(); as info) {
        <app-operator-details class="mt-2" [info]="info" />
      } @else if (legal.failed()) {
        <p class="field-error mt-2" role="alert">{{ t('legal.loadFailed') }}</p>
      }
    </section>
  `,
})
export class ImpressumPage {
  protected readonly legal = loadLegalInfo();
}
