import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import type { TakedownReason } from '../../core/api/models';
import { toApiProblem } from '../../core/api/problem';
import { GameApi } from '../../core/game/game-api';

export const TAKEDOWN_REASONS: readonly TakedownReason[] = [
  'Copyright',
  'Offensive',
  'Incorrect',
  'Other',
];

/** "Melden / Entfernen" (ADR-0003): reports a Meme; the API hides it at once until a Curator decides. */
@Component({
  selector: 'app-report-meme',
  imports: [FormsModule, TranslocoDirective],
  template: `
    <ng-container *transloco="let t">
      @if (!open()) {
        <button
          type="button"
          class="underline hover:text-ink"
          (click)="open.set(true)"
          data-testid="report-meme"
        >
          {{ t('game.report') }}
        </button>
      } @else {
        <form
          class="mt-2 space-y-2 text-left text-sm text-ink"
          (ngSubmit)="send()"
          data-testid="report-form"
        >
          <p class="font-semibold">{{ t('game.reportTitle') }}</p>
          <select class="field" name="reason" [(ngModel)]="reason" data-testid="report-reason">
            @for (r of reasons; track r) {
              <option [value]="r">{{ t('game.reportReason.' + r) }}</option>
            }
          </select>
          <textarea
            class="field"
            name="message"
            rows="2"
            maxlength="1000"
            [(ngModel)]="message"
            [placeholder]="t('game.reportMessage')"
          ></textarea>
          <input
            class="field"
            name="contact"
            maxlength="200"
            [(ngModel)]="contact"
            [placeholder]="t('game.reportContact')"
          />
          <p class="text-xs text-muted">{{ t('game.reportContactHint') }}</p>
          @if (error()) {
            <p class="field-error">{{ t('errors.' + error()) }}</p>
          }
          <div class="flex gap-2">
            <button type="submit" class="btn-primary" [disabled]="busy()" data-testid="report-send">
              {{ t('game.reportSend') }}
            </button>
            <button type="button" class="btn-ghost" (click)="open.set(false)">
              {{ t('game.reportCancel') }}
            </button>
          </div>
        </form>
      }
    </ng-container>
  `,
})
export class ReportMeme {
  readonly memeId = input.required<string>();
  readonly reported = output<void>();

  private readonly api = inject(GameApi);

  protected readonly reasons = TAKEDOWN_REASONS;
  protected readonly open = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected reason: TakedownReason = 'Copyright';
  protected message = '';
  protected contact = '';

  protected async send(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(
        this.api.report(this.memeId(), {
          reason: this.reason,
          message: this.message.trim() || null,
          contact: this.contact.trim() || null,
        }),
      );
      this.open.set(false);
      this.reported.emit();
    } catch (e) {
      this.error.set(toApiProblem(e).code);
    } finally {
      this.busy.set(false);
    }
  }
}
