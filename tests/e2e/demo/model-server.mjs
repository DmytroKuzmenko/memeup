// Stands in for the model provider while the demo is recorded: an OpenAI-compatible endpoint with one fixed answer per
// model name. No real model is called. record.sh routes every AI feature to it through the usual AI__… settings, so the
// Pipeline, its validation and the game run unchanged.
import { createServer } from 'node:http';

/** What the learner types in the demo, and the only answer the scripted grader knows. */
export const CAPTION = 'Nächste Mal fahre ich mit die Schnecke.';

const replies = {
  'demo-analysis': {
    isMeme: true,
    isGerman: true,
    transcript: 'BAHN: „NUR 5 MINUTEN VERSPÄTUNG“\nSCHNECKE: SCHON DA',
    scene: 'A cartoon of a tired train and a cheerful snail that has already overtaken it.',
    recognisedSource: null,
    safety: { category: 'None', severity: 'None', reason: null },
  },
  'demo-card': {
    transcript: 'BAHN: „NUR 5 MINUTEN VERSPÄTUNG“\nSCHNECKE: SCHON DA',
    en: {
      translation: 'Railway: “Only 5 minutes late.” Snail: already there.',
      humour: 'A snail is the slowest traveller there is, and it still arrives before the train.',
      kulturnotiz: 'Late trains are a national running joke: every German has a story about one.',
    },
    uk: {
      translation: 'Залізниця: «Лише 5 хвилин запізнення». Равлик: уже на місці.',
      humour: 'Равлик — найповільніший мандрівник, але навіть він приїжджає раніше за потяг.',
      kulturnotiz: 'Запізнення потягів — улюблений жарт німців.',
    },
    de: {
      translation: 'Die Bahn sagt: nur 5 Minuten zu spät. Die Schnecke ist schon da.',
      humour: 'Eine Schnecke ist sehr langsam. Trotzdem kommt sie vor dem Zug an.',
      kulturnotiz: 'Über späte Züge lachen alle Deutschen.',
    },
    vocabulary: [
      { term: 'die Verspätung', meaning: 'delay', note: null },
      { term: 'die Schnecke', meaning: 'snail', note: null },
    ],
    grammarFocus: 'schon da: “already there”, without a verb',
    cefrLevel: 'A2',
    sourceUncertain: false,
  },
  'demo-tasks': {
    tasks: [
      {
        type: 'TextChoice',
        prompt: 'Warum ist das lustig?',
        options: [
          { label: 'Sogar eine Schnecke ist schneller als der Zug.', isCorrect: true, correctAnswer: null },
          { label: 'Die Schnecke hat ihre Fahrkarte vergessen.', isCorrect: false, correctAnswer: null },
          { label: 'Der Zug kommt fünf Minuten zu früh.', isCorrect: false, correctAnswer: null },
        ],
        explanation: {
          en: '„Schon da“ means the snail has already arrived. The train has not.',
          uk: '„Schon da“ означає, що равлик уже приїхав. А потяг — ні.',
          de: '„Schon da“ heißt: Die Schnecke ist angekommen. Der Zug nicht.',
        },
      },
      {
        type: 'GapFill',
        prompt: 'Der Zug hat fünf Minuten ___.',
        options: [{ label: '___', isCorrect: false, correctAnswer: 'Verspätung' }],
        explanation: {
          en: '„Verspätung haben“ means to be late, for trains and buses.',
          uk: '„Verspätung haben“ означає запізнюватися — про потяги й автобуси.',
          de: '„Verspätung haben“ heißt: zu spät kommen. Das sagt man bei Zügen und Bussen.',
        },
      },
      {
        type: 'Anagram',
        prompt: 'Wer ist schneller als der Zug? Ordne die Buchstaben.',
        options: [{ label: 'E C K N S C H E', isCorrect: false, correctAnswer: 'SCHNECKE' }],
        explanation: {
          en: '„Die Schnecke“ is the snail.',
          uk: '„Die Schnecke“ — це равлик.',
          de: 'Die Schnecke ist ein sehr langsames Tier.',
        },
      },
      {
        type: 'CaptionIt',
        prompt: 'Schreib eine neue Bildunterschrift zum Meme.',
        options: [],
        explanation: {
          en: 'A good caption keeps the joke: the snail beats the train.',
          uk: 'Гарний підпис зберігає жарт: равлик швидший за потяг.',
          de: 'Eine gute Unterschrift behält den Witz: Die Schnecke ist schneller als der Zug.',
        },
        rubric: 'In German. Keeps the joke that the train is slower than the snail.',
        referenceAnswer: 'Steig um: Die Schnecke fährt pünktlich.',
      },
    ],
  },
  'demo-critic': { approve: true, problems: [] },
  'demo-grader': {
    score: 85,
    feedback: 'Great idea: taking the snail instead of the train keeps the joke. Two small endings to fix: it is „das Mal“, and „mit“ needs the dative.',
    correction: 'Nächstes Mal fahre ich mit der Schnecke.',
  },
};

function answer(request) {
  const reply = replies[request.model];
  // A grade for a text it was not written for would be a lie, so anything else is an error.
  const known = request.model !== 'demo-grader' || JSON.stringify(request.messages).includes(CAPTION);
  return reply && known ? JSON.stringify(reply) : undefined;
}

export function startModelServer(port) {
  return createServer(async (req, res) => {
    let body = '';
    for await (const chunk of req) body += chunk;
    const request = req.method === 'POST' && req.url.endsWith('/chat/completions') ? JSON.parse(body) : {};
    const content = answer(request);
    console.log(`${req.method} ${req.url} ${request.model ?? ''} -> ${content ? 200 : 404}`);
    res.writeHead(content ? 200 : 404, { 'content-type': 'application/json' });
    res.end(
      JSON.stringify(
        content
          ? {
              id: 'demo',
              object: 'chat.completion',
              created: 0,
              model: request.model,
              choices: [{ index: 0, message: { role: 'assistant', content }, finish_reason: 'stop' }],
              usage: { prompt_tokens: 1, completion_tokens: 1, total_tokens: 2 },
            }
          : { error: { message: 'no scripted answer' } },
      ),
    );
  }).listen(port, '127.0.0.1');
}

if (process.argv[2]) startModelServer(Number(process.argv[2]));
