import { Injectable } from '@angular/core';

/**
 * Keeps the refresh token across reloads. The access token lives only in memory.
 *
 * Trade-off: localStorage is readable by any script on the page, so an XSS bug could steal the refresh token.
 * The API limits the damage (rotation with reuse detection revokes a stolen family on first reuse).
 * Moving to an httpOnly cookie is the next step if the app ever renders untrusted HTML.
 */
@Injectable({ providedIn: 'root' })
export class TokenStorage {
  private static readonly KEY = 'memeup.refresh';

  get(): string | null {
    try {
      return localStorage.getItem(TokenStorage.KEY);
    } catch {
      return null;
    }
  }

  set(token: string): void {
    try {
      localStorage.setItem(TokenStorage.KEY, token);
    } catch {
      // Without storage the session simply ends on reload.
    }
  }

  clear(): void {
    try {
      localStorage.removeItem(TokenStorage.KEY);
    } catch {
      // nothing to clear
    }
  }
}
