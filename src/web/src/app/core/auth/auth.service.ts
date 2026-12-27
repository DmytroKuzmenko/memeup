import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { AccountDto, AuthResponse } from '../api/models';
import { TokenStorage } from './token-storage';

interface Session {
  accessToken: string;
  /** Epoch milliseconds. */
  expiresAt: number;
  account: AccountDto;
}

/** Refresh this long before expiry, so a request never leaves with a token about to lapse. */
const EXPIRY_MARGIN_MS = 30_000;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly storage = inject(TokenStorage);
  private readonly session = signal<Session | null>(null);
  private refreshing: Promise<boolean> | null = null;

  readonly account = computed(() => this.session()?.account ?? null);
  readonly isSignedIn = computed(() => this.session() !== null);
  readonly isGuest = computed(() => this.session()?.account.isGuest ?? false);
  readonly isCurator = computed(() => this.session()?.account.roles.includes('Curator') ?? false);

  /** Restores the session from a stored refresh token, if any. Runs once at start-up. */
  async restore(): Promise<void> {
    if (this.storage.get()) {
      await this.refresh();
    }
  }

  continueAsGuest(): Promise<void> {
    return this.establish(this.http.post<AuthResponse>('/api/auth/guest', null));
  }

  signIn(email: string, password: string): Promise<void> {
    return this.establish(this.http.post<AuthResponse>('/api/auth/login', { email, password }));
  }

  register(email: string, password: string, displayName: string | null): Promise<void> {
    return this.establish(
      this.http.post<AuthResponse>('/api/auth/register', { email, password, displayName }),
    );
  }

  /** Turns the current Guest into a registered Learner; progress is kept server-side. */
  completeRegistration(email: string, password: string, displayName: string | null): Promise<void> {
    return this.establish(
      this.http.post<AuthResponse>('/api/auth/complete-registration', {
        email,
        password,
        displayName,
      }),
    );
  }

  async signOut(): Promise<void> {
    const refreshToken = this.storage.get();
    this.clear();
    if (refreshToken) {
      // Best effort: the local session is already gone even if this call fails.
      await firstValueFrom(this.http.post('/api/auth/logout', { refreshToken })).catch(
        () => undefined,
      );
    }
  }

  /** Deletes the account with all its data. Guests have no password. The session ends only if it worked. */
  async deleteAccount(password: string | null): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/delete-account', { confirm: true, password }));
    this.clear();
  }

  /**
   * A valid access token, refreshing first if it is about to expire. Null when there is no session.
   */
  async accessToken(): Promise<string | null> {
    const current = this.session();
    if (!current) {
      return null;
    }

    if (current.expiresAt - Date.now() > EXPIRY_MARGIN_MS) {
      return current.accessToken;
    }

    return (await this.refresh()) ? this.session()!.accessToken : null;
  }

  /**
   * Exchanges the refresh token for a new pair. Concurrent callers share one request: refresh tokens
   * rotate, and sending the same one twice would look like token theft and revoke the session.
   */
  refresh(): Promise<boolean> {
    this.refreshing ??= this.doRefresh().finally(() => (this.refreshing = null));
    return this.refreshing;
  }

  private async doRefresh(): Promise<boolean> {
    const refreshToken = this.storage.get();
    if (!refreshToken) {
      this.clear();
      return false;
    }

    try {
      this.apply(
        await firstValueFrom(this.http.post<AuthResponse>('/api/auth/refresh', { refreshToken })),
      );
      return true;
    } catch {
      this.clear();
      return false;
    }
  }

  private async establish(request: Observable<AuthResponse>): Promise<void> {
    this.apply(await firstValueFrom(request));
  }

  private apply(response: AuthResponse): void {
    this.storage.set(response.refreshToken);
    this.session.set({
      accessToken: response.accessToken,
      expiresAt: Date.parse(response.accessTokenExpiresAt),
      account: response.account,
    });
  }

  private clear(): void {
    this.storage.clear();
    this.session.set(null);
  }
}
