import de from '../../../../public/i18n/de.json';
import en from '../../../../public/i18n/en.json';
import uk from '../../../../public/i18n/uk.json';
import { Language, LANGUAGES, initialLanguage } from './languages';

describe('initialLanguage', () => {
  it('prefers a saved choice', () => expect(initialLanguage('uk', ['de-DE'])).toBe('uk'));
  it('falls back to the first supported browser language', () =>
    expect(initialLanguage(null, ['fr-FR', 'de-AT', 'en'])).toBe('de'));
  it('defaults to English', () => expect(initialLanguage(null, ['fr-FR'])).toBe('en'));
  it('ignores an unsupported saved value', () =>
    expect(initialLanguage('xx', ['uk-UA'])).toBe('uk'));
});

describe('translations', () => {
  const files: Record<Language, unknown> = { de, en, uk };
  const keys = (value: unknown, prefix = ''): string[] =>
    Object.entries(value as Record<string, unknown>).flatMap(([k, v]) =>
      typeof v === 'object' && v !== null ? keys(v, `${prefix}${k}.`) : [`${prefix}${k}`],
    );

  it.each(LANGUAGES.filter((l) => l !== 'en'))('%s has the same keys as English', (lang) =>
    expect(keys(files[lang]).sort()).toEqual(keys(files.en).sort()),
  );
});
