import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import en from '../../../../public/i18n/en.json';
import { LegalInfo } from '../../core/api/models';
import { LANGUAGES } from '../../core/i18n/languages';
import { ImpressumPage } from './impressum.page';
import { PrivacyPage } from './privacy.page';
import { privacyText } from './privacy-text';

const nothing: LegalInfo = {
  operatorName: null,
  email: null,
  address: null,
  hostingProvider: null,
  answerGradingHosts: [],
  tracingHost: null,
};
const everything: LegalInfo = {
  operatorName: 'Erika Mustermann',
  email: 'kontakt@example.de',
  address: 'Musterweg 1, 12345 Musterstadt',
  hostingProvider: 'Example Hosting GmbH',
  answerGradingHosts: ['ai.example', 'fallback.example'],
  tracingHost: 'traces.example',
};

describe('privacyText', () => {
  const shape = (language: (typeof LANGUAGES)[number], info: LegalInfo | null) =>
    privacyText(language, info).map((s) => [s.id, s.paragraphs.length]);
  const text = (language: (typeof LANGUAGES)[number], info: LegalInfo | null) =>
    JSON.stringify(privacyText(language, info));

  it.each(LANGUAGES)('%s has the same sections and paragraphs as German', (language) => {
    for (const info of [null, nothing, everything]) {
      expect(shape(language, info)).toEqual(shape('de', info));
    }
  });

  it.each(LANGUAGES)('%s names every configured service', (language) => {
    const configured = text(language, everything);
    for (const name of [
      'Example Hosting GmbH',
      'ai.example',
      'fallback.example',
      'traces.example',
      'kontakt@example.de',
    ]) {
      expect(configured).toContain(name);
    }
  });

  it.each(LANGUAGES)('%s does not mention Langfuse while it is off', (language) => {
    expect(text(language, nothing)).not.toContain('Langfuse');
  });

  it('explains what happens to emails only when an address is shown', () => {
    const ids = (info: LegalInfo) => privacyText('de', info).map((s) => s.id);
    expect(ids(everything)).toContain('contact');
    expect(ids(nothing)).not.toContain('contact');
  });

  it('says that AI is off only when that is known', () => {
    expect(text('en', nothing)).toContain('currently switched off');
    expect(text('en', everything)).not.toContain('currently switched off');
    expect(text('en', null)).not.toContain('currently switched off');
  });
});

describe('legal pages', () => {
  async function open(page: Type<unknown>, info: LegalInfo | 'error') {
    TestBed.configureTestingModule({
      imports: [
        page,
        TranslocoTestingModule.forRoot({
          langs: { en },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(page);
    const request = TestBed.inject(HttpTestingController).expectOne('/api/legal');
    if (info === 'error') {
      request.flush(null, { status: 503, statusText: 'Service Unavailable' });
    } else {
      request.flush(info);
    }
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the operator without an address row while no address is set', async () => {
    const page = await open(ImpressumPage, { ...everything, address: null });

    expect(page.querySelector('[data-testid="operator"]')?.textContent).toContain(
      'Erika Mustermann',
    );
    expect(page.querySelector('a[href="mailto:kontakt@example.de"]')).not.toBeNull();
    expect(page.querySelector('[data-testid="operator-address"]')).toBeNull();
  });

  it('shows the address once it is set', async () => {
    const page = await open(ImpressumPage, everything);

    expect(page.querySelector('[data-testid="operator-address"]')?.textContent).toContain(
      'Musterweg 1, 12345 Musterstadt',
    );
  });

  it('says so when no details are set', async () => {
    const page = await open(ImpressumPage, nothing);

    expect(page.querySelector('[data-testid="operator-missing"]')).not.toBeNull();
  });

  it('keeps the privacy policy readable when the details cannot be loaded', async () => {
    const page = await open(PrivacyPage, 'error');

    expect(page.querySelector('[role="alert"]')).not.toBeNull();
    expect(page.querySelector('[data-testid="privacy-rights"]')).not.toBeNull();
  });
});
