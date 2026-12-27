import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { formatSeconds } from './task/answer';

/** Shows the time left until `deadline` (epoch ms) and emits `expired` once when it is reached. */
@Component({
  selector: 'app-countdown',
  host: { class: 'block' }, // the page spaces its children with margins, which inline elements ignore
  template: `
    <div class="flex items-center gap-3" role="timer" [attr.aria-label]="text()">
      <div class="h-2 flex-1 overflow-hidden rounded-full bg-line">
        <div
          class="h-full rounded-full transition-[width] duration-200 ease-linear"
          [class.bg-accent]="fraction() > 0.25"
          [class.bg-danger]="fraction() <= 0.25"
          [style.width.%]="fraction() * 100"
        ></div>
      </div>
      <span class="w-12 text-right font-mono text-sm tabular-nums" data-testid="countdown">{{
        text()
      }}</span>
    </div>
  `,
})
export class Countdown {
  readonly deadline = input.required<number>();
  readonly totalSeconds = input.required<number>();
  readonly paused = input(false);
  readonly expired = output<void>();

  private readonly now = signal(Date.now());
  private fired = false;

  protected readonly remaining = computed(() => Math.max(0, (this.deadline() - this.now()) / 1000));
  protected readonly fraction = computed(() => Math.min(1, this.remaining() / this.totalSeconds()));
  protected readonly text = computed(() => formatSeconds(this.remaining()));

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 250);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));

    effect(() => {
      if (!this.paused() && this.remaining() === 0 && !this.fired) {
        this.fired = true;
        this.expired.emit();
      }
    });
  }
}
