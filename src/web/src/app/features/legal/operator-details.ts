import { Component, input } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LegalInfo } from '../../core/api/models';

/** Name, address and email of the operator: only what is configured, never a placeholder. */
@Component({
  selector: 'app-operator-details',
  imports: [TranslocoDirective],
  host: { class: 'block' },
  template: `
    <ng-container *transloco="let t">
      @if (info().operatorName || info().address || info().email) {
        <address class="not-italic" data-testid="operator">
          @if (info().operatorName; as name) {
            <p class="font-semibold">{{ name }}</p>
          }
          @if (info().address; as address) {
            <p data-testid="operator-address">{{ address }}</p>
          }
          @if (info().email; as email) {
            <p>
              {{ t('legal.email') }}:&ngsp;<a class="underline" [href]="'mailto:' + email">{{
                email
              }}</a>
            </p>
          }
        </address>
      } @else {
        <p data-testid="operator-missing">{{ t('legal.noDetails') }}</p>
      }
    </ng-container>
  `,
})
export class OperatorDetails {
  readonly info = input.required<LegalInfo>();
}
