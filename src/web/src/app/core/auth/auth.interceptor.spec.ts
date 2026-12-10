import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthResponse } from '../api/models';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

const session = (token: string): AuthResponse => ({
  accessToken: token,
  accessTokenExpiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
  refreshToken: `refresh-for-${token}`,
  account: {
    id: 'a1',
    email: null,
    displayName: null,
    publicName: 'Gast',
    isGuest: true,
    roles: [],
  },
});

const flush = () => new Promise((resolve) => setTimeout(resolve));

describe('authInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  let auth: AuthService;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);

    const signIn = auth.continueAsGuest();
    http.expectOne('/api/auth/guest').flush(session('access-1'));
    await signIn;
  });

  afterEach(() => http.verify());

  it('adds the bearer token to API calls', async () => {
    const result = firstValueFrom(client.get('/api/game/themes'));
    await flush();

    const request = http.expectOne('/api/game/themes');
    expect(request.request.headers.get('Authorization')).toBe('Bearer access-1');
    request.flush([]);
    await result;
  });

  it('never sends the access token to public auth endpoints', async () => {
    const result = firstValueFrom(client.get('/api/auth/password-requirements'));

    const request = http.expectOne('/api/auth/password-requirements');
    expect(request.request.headers.has('Authorization')).toBe(false);
    request.flush({});
    await result;
  });

  it('refreshes once on 401 and retries with the new token', async () => {
    const result = firstValueFrom(client.get<unknown[]>('/api/game/themes'));
    await flush();
    http.expectOne('/api/game/themes').flush(null, { status: 401, statusText: 'Unauthorized' });
    await flush();

    http.expectOne('/api/auth/refresh').flush(session('access-2'));
    await flush();

    const retry = http.expectOne('/api/game/themes');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer access-2');
    retry.flush([]);
    expect(await result).toEqual([]);
  });
});
