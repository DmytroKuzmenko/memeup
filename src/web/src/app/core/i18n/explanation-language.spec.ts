import { explanationLanguage } from './explanation-language';

describe('explanationLanguage', () => {
  it('follows the UI language', () => {
    expect(explanationLanguage('uk', false)).toBe('Uk');
    expect(explanationLanguage('en', false)).toBe('En');
    expect(explanationLanguage('de', false)).toBe('De');
  });
  it('switches to simple German on request', () =>
    expect(explanationLanguage('uk', true)).toBe('De'));
  it('falls back to English for unknown UI languages', () =>
    expect(explanationLanguage('fr', false)).toBe('En'));
});
