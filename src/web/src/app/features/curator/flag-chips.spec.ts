import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { FlagChips, flagKind, isSeriousFlag } from './flag-chips';

describe('flag kinds', () => {
  it('maps pipeline flags to readable kinds', () => {
    expect(
      [
        'moderation:high:hate',
        'moderation:low:other',
        'suspected-injection',
        'critic:unresolved',
        'x',
      ].map(flagKind),
    ).toEqual(['moderationHigh', 'moderationLow', 'injection', 'critic', 'other']);
  });

  it('treats unsafe content and injection attempts as serious', () => {
    expect(
      [
        'moderation:high:hate',
        'moderation:low:other',
        'suspected-injection',
        'critic:unresolved',
      ].map(isSeriousFlag),
    ).toEqual([true, false, true, false]);
  });
});

describe('FlagChips', () => {
  it('renders one chip per flag, highlighting serious ones', async () => {
    await TestBed.configureTestingModule({
      imports: [
        FlagChips,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { defaultLang: 'en' },
        }),
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(FlagChips);
    fixture.componentRef.setInput('flags', ['moderation:high:hate', 'critic:unresolved']);
    await fixture.whenStable();

    const chips = [
      ...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="flag"]'),
    ];
    expect(chips.map((c) => c.getAttribute('title'))).toEqual([
      'moderation:high:hate',
      'critic:unresolved',
    ]);
    expect(chips.map((c) => c.classList.contains('text-danger'))).toEqual([true, false]);
  });
});
