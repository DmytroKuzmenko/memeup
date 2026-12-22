import { Component, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CuratorApi } from '../../core/curator/curator-api';

/** Shows a Meme's image fetched with the Curator's token (hidden Memes are not served publicly). */
@Component({
  selector: 'app-curator-image',
  template: `
    @if (src(); as url) {
      <img [src]="url" alt="" class="max-h-64 w-full rounded-xl object-contain" />
    }
  `,
})
export class CuratorImage {
  readonly memeId = input.required<string>();

  private readonly api = inject(CuratorApi);
  protected readonly src = signal<string | null>(null);

  constructor() {
    effect(async () => {
      const id = this.memeId();
      try {
        const blob = await firstValueFrom(this.api.memeImage(id));
        this.swap(URL.createObjectURL(blob));
      } catch {
        this.swap(null); // removed Memes have no image any more
      }
    });
    inject(DestroyRef).onDestroy(() => this.swap(null));
  }

  private swap(url: string | null): void {
    const old = this.src();
    if (old) URL.revokeObjectURL(old);
    this.src.set(url);
  }
}
