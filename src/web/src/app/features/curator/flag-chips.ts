import { Component, input } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';

/** Flags the Pipeline raised for the Curator (moderation, injection, critic), coloured by seriousness. */
@Component({
  selector: 'app-flag-chips',
  imports: [TranslocoDirective],
  template: `
    <span *transloco="let t" class="flex flex-wrap gap-1">
      @for (flag of flags(); track flag) {
        <span
          class="rounded-full px-2 py-0.5 text-xs font-medium"
          [class.bg-danger/15]="isSerious(flag)"
          [class.text-danger]="isSerious(flag)"
          [class.bg-accent/30]="!isSerious(flag)"
          [title]="flag"
          data-testid="flag"
          >{{ t('curator.flags.' + kind(flag)) }}</span
        >
      }
    </span>
  `,
})
export class FlagChips {
  readonly flags = input.required<readonly string[]>();

  protected readonly kind = flagKind;
  protected readonly isSerious = isSeriousFlag;
}

/** The i18n key (under curator.flags) for a flag raised by the Pipeline. */
export function flagKind(flag: string): string {
  if (flag.startsWith('moderation:high')) return 'moderationHigh';
  if (flag.startsWith('moderation:')) return 'moderationLow';
  if (flag === 'suspected-injection') return 'injection';
  if (flag === 'critic:unresolved') return 'critic';
  return 'other';
}

/** Flags a Curator must not overlook: unsafe content and injection attempts. */
export function isSeriousFlag(flag: string): boolean {
  return flag.startsWith('moderation:high') || flag === 'suspected-injection';
}
