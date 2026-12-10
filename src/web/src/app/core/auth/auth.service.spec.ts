import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthResponse } from '../api/models';
import { AuthService } from './auth.service';
import { TokenStorage } from './token-storage';

function response(overrides: Partial<AuthResponse> = {}): AuthResponse {
  return {
    accessToken: 'access-1',
    accessTokenExpiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
    refreshToken: 'refresh-2',
    account: {
      id: 'a1',
      email: null,
      displayName: null,
      publicName: 'Gast 4F2A',
      isGuest: true,
      roles: [],
    },
    ...overrides,
  };
}

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;
  let storage: TokenStorage;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
    storage = TestBed.inject(TokenStorage);
  });

  afterEach(() => http.verify());

  it('starts a guest session and stores only the refresh token', async () => {
    const done = auth.continueAsGuest();
    http.expectOne('/api/auth/guest').flush(response());
    await done;

    expect(auth.isSignedIn()).toBe(true);
    expect(auth.isGuest()).toBe(true);
    expect(storage.get()).toBe('refresh-2');
    expect(JSON.stringify(localStorage)).not.toContain('access-1');
  });

  it('does not call the API on restore without a stored token', async () => {
    await auth.restore();

    http.expectNone('/api/auth/refresh');
    expect(auth.isSignedIn()).toBe(false);
  });

  it('shares one refresh request between concurrent callers', async () => {
    storage.set('refresh-1');

    const first = auth.refresh();
    const second = auth.refresh();
    const request = http.expectOne('/api/auth/refresh');
    expect(request.request.body).toEqual({ refreshToken: 'refresh-1' });
    request.flush(response());

    expect(await first).toBe(true);
    expect(await second).toBe(true);
    expect(storage.get()).toBe('refresh-2');
  });

  it('clears the session when refresh is rejected', async () => {
    storage.set('stolen-or-expired');

    const result = auth.refresh();
    http.expectOne('/api/auth/refresh').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(await result).toBe(false);
    expect(auth.isSignedIn()).toBe(false);
    expect(storage.get()).toBeNull();
  });

  it('refreshes before handing out a token that is about to expire', async () => {
    const signIn = auth.continueAsGuest();
    http
      .expectOne('/api/auth/guest')
      .flush(response({ accessTokenExpiresAt: new Date(Date.now() + 5_000).toISOString() }));
    await signIn;

    const token = auth.accessToken();
    await Promise.resolve();
    http.expectOne('/api/auth/refresh').flush(response({ accessToken: 'access-2' }));

    expect(await token).toBe('access-2');
  });
});
