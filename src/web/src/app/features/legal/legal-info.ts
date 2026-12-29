import { HttpClient } from '@angular/common/http';
import { inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { LegalInfo } from '../../core/api/models';

/** Loads who runs this installation and which services it uses. Call in an injection context. */
export function loadLegalInfo() {
  const http = inject(HttpClient);
  const info = signal<LegalInfo | null>(null);
  const failed = signal(false);

  firstValueFrom(http.get<LegalInfo>('/api/legal')).then(
    (value) => info.set(value),
    () => failed.set(true),
  );

  return { info: info.asReadonly(), failed: failed.asReadonly() };
}
