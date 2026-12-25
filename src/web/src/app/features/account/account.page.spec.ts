import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import en from '../../../../public/i18n/en.json';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { TokenStorage } from '../../core/auth/token-storage';
import { AccountPage } from './account.page';

const flush = () => new Promise((resolve) => setTimeout(resolve));

describe('AccountPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AccountPage>;

  async function open(isGuest: boolean, roles: string[] = []): Promise<void> {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [
        AccountPage,
        TranslocoTestingModule.forRoot({
          langs: { en },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const signIn = TestBed.inject(AuthService).signIn('lena@example.de', 'secret password');
    http.expectOne('/api/auth/login').flush({
      accessToken: 'access-1',
      accessTokenExpiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
      refreshToken: 'refresh-1',
      account: {
        id: 'a1',
        email: isGuest ? null : 'lena@example.de',
        displayName: null,
        publicName: 'Lena',
        isGuest,
        roles,
      },
    });
    await signIn;
    fixture = TestBed.createComponent(AccountPage);
    await settle();
  }

  async function settle(): Promise<void> {
    await flush();
    fixture.detectChanges();
    await fixture.whenStable();
  }

  const find = <T extends HTMLElement>(id: string) =>
    (fixture.nativeElement as HTMLElement).querySelector<T>(`[data-testid="${id}"]`);
  const button = () => find<HTMLButtonElement>('delete-account')!;

  async function type(password: string): Promise<void> {
    const input = find<HTMLInputElement>('delete-password')!;
    input.value = password;
    input.dispatchEvent(new Event('input'));
    await settle();
  }

  async function confirm(): Promise<void> {
    find<HTMLInputElement>('delete-confirm')!.click();
    await settle();
  }

  afterEach(() => http.verify());

  it('needs the password and the confirmation, then deletes and forgets the session', async () => {
    await open(false);
    expect(button().disabled).toBe(true);
    await confirm();
    expect(button().disabled).toBe(true);
    await type('secret password');
    expect(button().disabled).toBe(false);

    button().click();
    await flush();
    const request = http.expectOne('/api/auth/delete-account');
    expect(request.request.body).toEqual({ confirm: true, password: 'secret password' });
    expect(request.request.headers.get('Authorization')).toBe('Bearer access-1');
    request.flush(null, { status: 204, statusText: 'No Content' });
    await settle();

    expect(find('account-deleted')).not.toBeNull();
    expect(TestBed.inject(AuthService).isSignedIn()).toBe(false);
    expect(TestBed.inject(TokenStorage).get()).toBeNull();
  });

  it('asks a guest only for the confirmation', async () => {
    await open(true);
    expect(find('delete-password')).toBeNull();
    await confirm();

    button().click();
    await flush();
    const request = http.expectOne('/api/auth/delete-account');
    expect(request.request.body).toEqual({ confirm: true, password: null });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await settle();

    expect(find('account-deleted')).not.toBeNull();
  });

  it('keeps the session when the password is wrong', async () => {
    await open(false);
    await type('wrong');
    await confirm();

    button().click();
    await flush();
    http.expectOne('/api/auth/delete-account').flush(
      {
        type: 'https://memeup.de/problems/validation',
        errors: { password: ['PasswordMismatch'] },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await settle();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain(
      en.validation.PasswordMismatch,
    );
    expect(TestBed.inject(AuthService).isSignedIn()).toBe(true);
  });

  it('offers no deletion to a Curator', async () => {
    await open(false, ['Curator']);
    expect(find('delete-account')).toBeNull();
  });
});
