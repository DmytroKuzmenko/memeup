import { Component } from '@angular/core';

/**
 * Logo: a meme frame (caption on top, caption below, a smile in between) next to a one-colour wordmark.
 * Uses currentColor so it follows light and dark themes; the accent appears only in the bottom caption.
 */
@Component({
  selector: 'app-logo',
  template: `
    <span class="inline-flex items-center gap-2">
      <svg viewBox="0 0 32 32" class="h-8 w-8" aria-hidden="true" focusable="false">
        <rect
          x="3"
          y="3"
          width="26"
          height="26"
          rx="7"
          fill="none"
          stroke="currentColor"
          stroke-width="2.5"
        />
        <rect x="8.5" y="8" width="15" height="3" rx="1.5" fill="currentColor" />
        <path
          d="M11.5 15.5q4.5 3.8 9 0"
          fill="none"
          stroke="currentColor"
          stroke-width="2.2"
          stroke-linecap="round"
        />
        <rect x="10.5" y="21" width="11" height="3" rx="1.5" class="fill-accent" />
      </svg>
      <span class="font-display text-xl font-extrabold tracking-tight">MemeUp</span>
    </span>
  `,
})
export class Logo {}
