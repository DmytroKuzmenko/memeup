# MemeUp — Product Requirements (v1)

Status: accepted · Target: v1 in 6 weeks · Domain: memeup.de

Terms are defined in [CONTEXT.md](../CONTEXT.md). Key decisions are in [docs/adr](./adr).

## 1. Why

MemeUp started as a prototype in the Fast Track programme. It had a working game engine (Themes → Levels → Tasks, scoring, leaderboard, Guests), but every piece of content was written by hand and there was no AI.

v1 turns it into a public **portfolio project** that shows senior-level engineering for integrating AI into a real product. It is not built for investors or for growth metrics.

The product idea: German humour is hard to get as a learner. Memes, film scenes and everyday absurdities (Deutsche Bahn, Bürokratie, Pfand) are full of slang, wordplay and cultural context. AI is good at explaining *why something is funny* and turning that into practice.

## 2. Goals

1. A Learner can play through real German Memes, understand the joke, and practise the language behind it in de, en or uk.
2. A Visitor can understand the AI engineering within 5 minutes through the Sandbox, AI Insights, the README and a 2–3 minute video.
3. The repository reads like production work: clear architecture, ADRs, tests, evals, CI/CD and observability.
4. AI costs stay at a small monthly budget, enforced by the system rather than by hope.

## 3. Non-goals

- Generating memes from scratch, or imitating characters or styles of specific works.
- Investor metrics, monetisation or growth features.
- Full spaced-repetition system, native mobile apps or social features.
- Speech and pronunciation features in v1.
- MCP server in v1 (stretch, only if time is left after week 5).

## 4. People

| Who | Needs |
|---|---|
| **Learner** (B1-ish, A2–C1 supported) | Fun, short sessions, an explanation of the joke, explanations in their language |
| **Guest** | To try without signing up. Gets stricter AI limits |
| **Curator** (the author) | To turn a URL into a reviewed, publishable Meme Card in minutes |
| **Visitor** (hiring manager, tech lead) | To see the AI engineering quickly, without an account |

## 5. Scope

### 5.1 Learner experience
- Themes as top-level groups (Deutsche Bahn, Bürokratie, Essen & Trinken, Arbeit & Feierabend, Regionen & Dialekte, Film & TV-Klassiker). CEFR Level is a badge and a filter.
- Levels unlock in order. Existing scoring by attempt, timer and leaderboard are kept.
- **"Nächstes Meme für mich"**: picks the next Meme from the Learner's CEFR Level and recent mistakes.
- Meme Card view: the Enhanced Copy or embed with attribution, transcript, translation, humour explanation and Kulturnotiz.
- Explanation Language follows the UI (de, en, uk), plus an **"Erklär's auf Deutsch"** toggle for simple B1 German.
- Choice Tasks (Anagram, ImageChoice, TextChoice, GapFill, Matching).
- **Free-Answer Tasks**: *Caption It* and *Explain the Joke*, graded by AI with feedback.
- **Tutor** ("Warum ist das lustig?"): a streaming chat about one Meme.
- **"Melden / Entfernen"** on every Meme. It creates a Takedown Request and hides the Meme immediately.

### 5.2 Curation
- Submit a Meme by URL or upload → a Pipeline Run → the Review Queue.
- From week 5, **Candidates** are ingested from Reddit (r/ich_iel) and Giphy, scored by AI and placed in the Review Queue.
- Review Queue: approve, edit or reject. Curator edits feed the Golden Set.
- Read-only demo Curator account for Visitors.

### 5.3 Showcase
- **Sandbox** ("Analyze a meme"): a Visitor submits a URL and watches the Pipeline steps stream live (SSE). Strictly rate-limited. The result is not published.
- **AI Insights** (`/ai-insights`): 7-day cost, p50/p95 latency, cache hit rate, Eval Run scores per Prompt Version, and models in use per feature.
- README with an architecture diagram, Playwright-recorded GIFs, and a 2–3 minute English demo video.

## 6. AI design

### 6.1 Pipeline (offline, human-in-the-loop)
1. **Moderation**: reject NSFW and hateful content.
2. **Vision analysis + OCR**: transcript and description of the scene.
3. **Meme Card generation**: translation, humour explanation in all Explanation Languages, Kulturnotiz (grounded by RAG over curated culture notes), vocabulary and slang, grammar focus, CEFR Level.
4. **Task generation**: 3–5 Choice Tasks, plus Free-Answer Tasks with rubrics.
5. **Critic**: a second model checks for a single correct answer, CEFR fit, no invented facts and translation accuracy. Failures go back to step 3 or 4 with feedback.
6. **Canned Answers**: 3–5 common Tutor questions answered in advance.
7. **Media**: Enhanced Copy (upscale, de-artefact), or a Fallback Illustration when the original is unusable.
8. → Review Queue.

Runs are asynchronous background jobs with an outbox and idempotency. Steps stream to the UI over SSE.

### 6.2 Runtime AI
- Tutor answers go through a **tiered cache**: Canned Answer → exact cache → semantic cache (pgvector, per Meme, similarity threshold) → LLM (streaming, written back to the cache).
- Free-Answer grading uses only an exact cache, on a cheap model.

### 6.3 Cross-cutting engineering
| Concern | Approach |
|---|---|
| Providers | `Microsoft.Extensions.AI` `IChatClient`. Model per feature set in config. OpenAI-compatible endpoints (DeepSeek, OpenRouter and others). Separate vision and image models |
| Resilience | Polly retries, circuit breaker and fallback provider per feature |
| Cost control | Daily spend cap per feature, global kill switch, Guest and Sandbox rate limits |
| Prompts | Prompts as code in `prompts/`, versioned. The Prompt Version is recorded on every call |
| Output | Structured output, JSON-schema validation and a repair loop |
| Safety | Meme text treated as untrusted input (prompt-injection defences plus adversarial Golden Set cases), moderation |
| Quality | Golden Set of 20–30 Memes. Rule checks plus LLM-as-judge. Model and prompt comparison reports |
| Observability | OpenTelemetry with `gen_ai.*` semantic conventions → Aspire dashboard locally, Langfuse Cloud in prod. AI Insights publicly |

## 7. Legal and content

- Enhanced Copies are stored with attribution and a link to the original. Takedown Requests hide content immediately.
- No imitation of recognisable characters or styles. Fallback Illustrations are neutral.
- **Impressum** and **Datenschutzerklärung** are required on memeup.de before launch.
- Meme media is never committed to the repository. A seed script runs a list of source URLs through the Pipeline.

## 8. Non-functional

- AI budget of about $20 a month, enforced by the budget guard.
- Few users expected. A single VPS with Docker Compose and Traefik is enough.
- PWA, mobile-first.
- Code licence: AGPL-3.0.

## 9. Engineering

- One repository with a .NET 10 modular monolith (API and Worker), an Angular PWA and .NET Aspire for local orchestration.
- Selective port from the prototype (domain, auth with Guests, game logic, level locking). Surveys are dropped. A fresh initial migration. All old content is replaced.
- CI on GitHub Actions with path filters: unit tests, Testcontainers integration tests (recorded LLM responses, no live calls), Playwright e2e. **Eval Runs on PRs that touch `prompts/` or model config**, with the report posted as a PR comment.
- CD: images pushed to GHCR, then `docker compose pull` on the server. No staging.

## 10. Milestones

| Week | Outcome |
|---|---|
| 1 | Foundation: repo, Aspire, ported core, .NET 10, CI/CD, memeup.de, legal pages |
| 2 | AI foundation: model routing, resilience, budget, tracing, prompts as code, Pipeline v1 |
| 3 | Quality: moderation, injection defence, critic, media, Review Queue, Golden Set and evals in CI |
| 4 | Runtime AI: Free-Answer Tasks, Tutor with tiered cache, three Explanation Languages, "Nächstes Meme" |
| 5 | Showcase: async Pipeline and SSE Sandbox, AI Insights, Candidate ingestion, RAG for Kulturnotiz, Curator feedback loop |
| 6 | Launch: about 40 Memes in 5–6 Themes, README, diagram, GIFs, video, demo Curator, make the repo public |

By the end of week 3 there must be a Pipeline that can be shown, even if later weeks slip.

## 11. Definition of done for v1

- memeup.de serves the app over HTTPS with Impressum and Datenschutz.
- About 40 approved Memes across 5–6 Themes, each with 3–5 Tasks.
- Sandbox, Tutor and Free-Answer grading work within the budget caps.
- Eval Runs run in CI. AI Insights shows real data.
- README, ADRs, diagram, GIFs and video are published, and the repository is public.
