import { anagramLetters, formatSeconds, gapSegments, toRequest } from './answer';
import { GameTask } from '../../../core/api/models';

describe('gapSegments', () => {
  it('pairs each blank with the option in order', () => {
    expect(gapSegments('Der ICE hat ___ Minuten ___.', ['a', 'b'])).toEqual([
      { kind: 'text', text: 'Der ICE hat ' },
      { kind: 'gap', optionId: 'a', index: 0 },
      { kind: 'text', text: ' Minuten ' },
      { kind: 'gap', optionId: 'b', index: 1 },
      { kind: 'text', text: '.' },
    ]);
  });

  it('handles a leading blank', () =>
    expect(gapSegments('___ ist pünktlich.', ['a'])?.[0]).toEqual({
      kind: 'gap',
      optionId: 'a',
      index: 0,
    }));

  it('returns null when blanks and options disagree', () => {
    expect(gapSegments('Kein Platzhalter', ['a'])).toBeNull();
    expect(gapSegments(null, ['a'])).toBeNull();
  });
});

describe('anagramLetters', () => {
  it('ignores spacing between letters', () =>
    expect(anagramLetters('S L E G I')).toEqual(['S', 'L', 'E', 'G', 'I']));
  it('keeps umlauts as single letters', () =>
    expect(anagramLetters('ÜBER')).toEqual(['Ü', 'B', 'E', 'R']));
});

describe('formatSeconds', () => {
  it('formats minutes and seconds', () => expect(formatSeconds(65)).toBe('1:05'));
  it('rounds up and never goes negative', () => {
    expect(formatSeconds(0.2)).toBe('0:01');
    expect(formatSeconds(-3)).toBe('0:00');
  });
});

describe('toRequest', () => {
  it('maps text answers to the API shape', () => {
    const task = { attemptToken: 't1' } as GameTask;
    expect(
      toRequest(task, { selectedOptionIds: [], textAnswers: { o1: 'Gleis' }, complete: true }),
    ).toEqual({
      attemptToken: 't1',
      selectedOptionIds: [],
      textAnswers: [{ optionId: 'o1', text: 'Gleis' }],
    });
  });

  it('sends a free answer as freeText', () => {
    const task = { attemptToken: 't2' } as GameTask;
    expect(
      toRequest(task, {
        selectedOptionIds: [],
        textAnswers: {},
        freeText: 'Pünktlich?',
        complete: true,
      }),
    ).toEqual({
      attemptToken: 't2',
      selectedOptionIds: [],
      textAnswers: [],
      freeText: 'Pünktlich?',
    });
  });
});
