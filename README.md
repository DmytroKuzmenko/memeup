# MemeUp

**Learn German through real memes, and finally get the joke.**

MemeUp takes real German memes, film and cartoon moments and everyday absurdities (Deutsche Bahn, Bürokratie, Pfand…). AI explains the local humour and turns each one into exercises.

> 🚧 **Status:** v1 in development. Live at [memeup.de](https://memeup.de) once launched.

## What this project demonstrates

- An offline, human-in-the-loop **AI Pipeline**: moderation → vision analysis → Meme Card → Task generation → critic → Curator review
- **Provider-agnostic model routing** with cheap models, fallback providers, circuit breakers and enforced budget caps
- A **tiered answer cache** (pre-generated → exact → semantic via pgvector → LLM)
- **Prompts as code** with a Golden Set and **Eval Runs in CI**
- **Observability** with OpenTelemetry `gen_ai.*` traces and a public AI Insights page

## Run locally

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 24](https://nodejs.org), Docker, and the Aspire CLI (`dotnet tool install -g Aspire.Cli`).

```bash
git clone https://github.com/DmytroKuzmenko/memeup.git
cd memeup
aspire run
```

This starts PostgreSQL (with pgvector), the API, the Pipeline Worker and the Angular app. The Aspire dashboard link shows logs, traces and metrics for all of them.

### AI models

Each AI feature (`MemeAnalysis`, `CardGeneration`, `TaskGeneration`, `Critic`, `Tutor`, `AnswerGrading`) is routed to its own provider and model ([ADR-0005](docs/adr/0005-provider-agnostic-model-routing.md)). Any OpenAI-compatible endpoint works. Without configuration the app still runs; an unconfigured feature only fails when it is used.

```bash
cd src/MemeUp.Api   # same keys for src/MemeUp.Worker
dotnet user-secrets set "AI:Providers:deepseek:Endpoint" "https://api.deepseek.com/v1"
dotnet user-secrets set "AI:Providers:deepseek:ApiKey"   "<key>"
dotnet user-secrets set "AI:Features:TaskGeneration:Provider" "deepseek"
dotnet user-secrets set "AI:Features:TaskGeneration:Model"    "deepseek-chat"
```

A feature can name a fallback (`AI:Features:TaskGeneration:Fallback:Provider` / `:Model`). Calls are retried on transient errors, protected by a circuit breaker per model, and fail over to the fallback when the primary is down ([ADR-0010](docs/adr/0010-ai-resilience-per-model-target.md)).

Typed answers come from `GetObjectAsync<T>(prompt)`. The JSON schema is generated from `T`; the answer is parsed and validated (DataAnnotations plus the type's own `ISelfValidating` checks); and invalid output is sent back to the model with the list of problems, up to two repair rounds. For providers without `json_schema` support, set `AI:Features:<feature>:NativeJsonSchema=false` and the schema goes into the prompt instead.

Spending is capped before any call is made: a kill switch (`AI:Budget:Enabled`), a daily cap per feature and a total daily cap (default $0.70, about $20 a month). Every call is recorded in the `AiUsage` table. When a cap is hit, the API answers with a 503 `ai-unavailable` problem instead of calling the provider.

**Every model needs a price** (`AI:Pricing:Models:<model>`), fallbacks included: a model without one is never called, and the feature answers 503 `ai-unavailable`. A free model, such as a local server, needs an explicit `0`. The numbers below are placeholders; take real ones from your provider's price list.

```bash
dotnet user-secrets set "AI:Pricing:Models:<model>:InputPerMillion"  "1.00"   # example, USD per million tokens
dotnet user-secrets set "AI:Pricing:Models:<model>:OutputPerMillion" "2.00"   # example
dotnet user-secrets set "AI:Pricing:Models:<image model>:PerImage"   "0.05"   # example, USD per image
```

Each call reserves an upper estimate of its cost first, so parallel calls in one process cannot together pass a cap. Chat calls are sent with an output limit of `AI:Budget:MaxOutputTokens` (8192) unless the caller sets one. A call that was cancelled or failed after sending is charged the estimate. The Api and the Worker do not see each other's calls in flight, and a single call may still cross a cap by its own cost.

**Langfuse**: set `Langfuse:PublicKey` and `Langfuse:SecretKey` (optionally `Langfuse:BaseUrl`), and AI spans are also exported to Langfuse over OTLP/HTTP, with the model, tokens, prompt version, failovers and repairs ([ADR-0008](docs/adr/0008-observability-otel-langfuse.md)). Only `MemeUp.AI` spans go there; HTTP and SQL spans stay in the Aspire dashboard or your default OTLP backend.

**Free-Answer grading** (`AnswerGrading`, *Caption It* and *Explain the Joke*): a cheap model grades the Learner's German answer against the Task's rubric (0–100, 60 passes) and gives feedback in their Explanation Language. Before any model call: answers that try to instruct the grader score 0 without a call, and the exact-match cache answers repeats (whitespace and Unicode normalised, case kept; the key is a hash of Task, rubric, prompt version, language and answer, so the Learner's text is not stored; a cached grade expires after 90 days). Only real model calls count against the per-Learner AI rate limit, and if AI is unavailable the attempt stays open ([ADR-0006](docs/adr/0006-tiered-cache-with-pgvector.md)).

`Illustration` is the one image feature: it goes to an OpenAI-compatible `/images/generations` endpoint (OpenAI, Together, …) and is priced per image (`AI:Pricing:Models:<model>:PerImage`). It draws Fallback Illustrations; without it, Curators still get a plain typographic version.

In production the same settings come from environment variables (`AI__Providers__deepseek__ApiKey`, …). Every call emits an OpenTelemetry `gen_ai` span (model, tokens, latency, no message content).

## Repository layout

```
src/
  MemeUp.AppHost/          Aspire orchestration
  MemeUp.ServiceDefaults/  OpenTelemetry, health checks, resilience
  MemeUp.Api/              ASP.NET Core API (vertical slices)
  MemeUp.Worker/           Pipeline worker
  MemeUp.AI/               Model routing, caching, guardrails
  web/                     Angular PWA
prompts/                   Versioned prompts
evals/                     Golden Set and eval harness
tests/                     .NET tests
deploy/                    Production compose files
docs/                      PRD and ADRs
```

## Docs

- [Product requirements](docs/PRD.md)
- [Domain language](CONTEXT.md)
- [What account deletion removes](docs/ACCOUNT-DELETION.md)
- [Architecture decisions](docs/adr)

## Stack

.NET 10 · ASP.NET Core · EF Core · PostgreSQL + pgvector · .NET Aspire · Microsoft.Extensions.AI · Angular PWA · Tailwind · OpenTelemetry · Langfuse · GitHub Actions · Docker

## License

[AGPL-3.0](LICENSE)
