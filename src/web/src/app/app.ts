import { Component, effect, inject } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { TranslocoService } from '@jsverse/transloco';
import { toSignal } from '@angular/core/rxjs-interop';
import { Shell } from './layout/shell';

@Component({
  selector: 'app-root',
  imports: [Shell],
  template: '<app-shell />',
})
export class App {
  constructor() {
    const document = inject(DOCUMENT);
    const language = toSignal(inject(TranslocoService).langChanges$);
    // Keep <html lang> in sync for screen readers and hyphenation.
    effect(() => (document.documentElement.lang = language() ?? 'en'));
  }
}
