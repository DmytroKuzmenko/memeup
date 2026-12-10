export const LANGUAGES = ['de', 'en', 'uk'] as const;
export type Language = (typeof LANGUAGES)[number];

export const LANGUAGE_NAMES: Record<Language, string> = {
  de: 'Deutsch',
  en: 'English',
  uk: 'Українська',
};

const STORAGE_KEY = 'memeup.language';

export function isLanguage(value: string | null | undefined): value is Language {
  return !!value && (LANGUAGES as readonly string[]).includes(value);
}

/** Saved choice first, then the browser's preferences, then English. */
export function initialLanguage(
  saved: string | null = safeGet(STORAGE_KEY),
  browser: readonly string[] = globalThis.navigator?.languages ?? [],
): Language {
  if (isLanguage(saved)) {
    return saved;
  }

  const match = browser.map((l) => l.slice(0, 2).toLowerCase()).find(isLanguage);
  return match ?? 'en';
}

export function saveLanguage(language: Language): void {
  try {
    localStorage.setItem(STORAGE_KEY, language);
  } catch {
    // Storage can be unavailable (private mode); the choice then lasts for this visit.
  }
}

function safeGet(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}
