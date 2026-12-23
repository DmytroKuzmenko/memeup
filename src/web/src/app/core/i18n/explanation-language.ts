import { Injectable, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslocoService } from '@jsverse/transloco';
import { ExplanationLanguage } from '../api/models';
import { Language, isLanguage } from './languages';

const STORAGE_KEY = 'memeup.explainInGerman';

const BY_UI_LANGUAGE: Record<Language, ExplanationLanguage> = { de: 'De', en: 'En', uk: 'Uk' };

/** The UI language decides, unless "Erklär's auf Deutsch" asks for simple German. */
export function explanationLanguage(ui: string, inGerman: boolean): ExplanationLanguage {
  return inGerman ? 'De' : isLanguage(ui) ? BY_UI_LANGUAGE[ui] : 'En';
}

/**
 * The Learner's Explanation Language. "Erklär's auf Deutsch" is a step up for learners who read the UI
 * in English or Ukrainian; the choice is remembered on this device.
 */
@Injectable({ providedIn: 'root' })
export class ExplanationLanguageService {
  private readonly ui = toSignal(inject(TranslocoService).langChanges$, { initialValue: 'en' });

  readonly inGerman = signal(load());
  readonly language = computed(() => explanationLanguage(this.ui(), this.inGerman()));
  /** A German UI already explains in German, so the toggle has nothing to switch. */
  readonly toggleable = computed(() => this.ui() !== 'de');

  setInGerman(value: boolean): void {
    this.inGerman.set(value);
    try {
      localStorage.setItem(STORAGE_KEY, String(value));
    } catch {
      // Storage can be unavailable (private mode); the choice then lasts for this visit.
    }
  }
}

function load(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'true';
  } catch {
    return false;
  }
}
