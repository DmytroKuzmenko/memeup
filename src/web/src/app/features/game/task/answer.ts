import { GameTask, SubmitAnswerRequest } from '../../../core/api/models';

/** What a task view reports upward: the answer so far and whether it can be submitted. */
export interface AnswerDraft {
  selectedOptionIds: string[];
  textAnswers: Record<string, string>;
  /** Free-Answer Tasks: the Learner's own text. */
  freeText?: string;
  complete: boolean;
}

/** Matches the API's limit for Free-Answer Tasks. */
export const FREE_ANSWER_MAX = 500;

export const EMPTY_DRAFT: AnswerDraft = { selectedOptionIds: [], textAnswers: {}, complete: false };

export function toRequest(task: GameTask, draft: AnswerDraft): SubmitAnswerRequest {
  const textAnswers = Object.entries(draft.textAnswers).map(([optionId, text]) => ({
    optionId,
    text,
  }));
  return {
    attemptToken: task.attemptToken,
    selectedOptionIds: draft.selectedOptionIds,
    textAnswers,
    ...(draft.freeText !== undefined ? { freeText: draft.freeText } : {}),
  };
}

export type GapSegment =
  { kind: 'text'; text: string } | { kind: 'gap'; optionId: string; index: number };

/** The blank marker Curators and the Pipeline use in GapFill headers. */
const GAP = /_{3,}/g;

/**
 * Splits a GapFill header into text and gaps, pairing the n-th gap with the n-th option.
 * Returns null when the counts disagree, so the view can fall back to plain inputs.
 */
export function gapSegments(
  header: string | null,
  optionIds: readonly string[],
): GapSegment[] | null {
  if (!header) {
    return null;
  }

  const parts = header.split(GAP);
  if (parts.length - 1 !== optionIds.length || optionIds.length === 0) {
    return null;
  }

  return parts.flatMap((text, i): GapSegment[] => {
    const segments: GapSegment[] = text ? [{ kind: 'text', text }] : [];
    return i < optionIds.length
      ? [...segments, { kind: 'gap', optionId: optionIds[i], index: i }]
      : segments;
  });
}

/** Anagram letters from a label such as "S L E G I" or "SLEGI". */
export function anagramLetters(label: string): string[] {
  return [...label.replace(/\s+/g, '')];
}

/** "1:05" style countdown text. */
export function formatSeconds(total: number): string {
  const seconds = Math.max(0, Math.ceil(total));
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
}
