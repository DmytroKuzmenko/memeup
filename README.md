# MemeUp

**Learn German through real memes, and finally get the joke.**

German memes are hard for learners: they are full of slang, wordplay and cultural references. MemeUp takes a meme, lets AI models explain the joke and draft exercises, and has a person approve the result before learners play it.

**Status:** in development, not launched. The game, the AI pipeline and the review area work. [What is planned](#planned) is listed separately.

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/demo.png">
  <img src="docs/images/demo.gif" width="600" alt="Recording of the game: a guest opens a level about a train that is slower than a snail, picks the reason why the meme is funny, fills a gap, writes a German caption and gets a grade with a correction.">
</picture>

*The real app on a local stack, with scripted model answers: the explanation, the tasks and the grade were written by hand for this recording, not by an AI model. The meme was [drawn for this project](tests/e2e/demo/meme.svg). [Record it again](#record-the-demo).*

## What works today

- **Game:** themes, levels that unlock in order, seven task types, a timer, points and a leaderboard. Guests can play without an account. The interface and the explanations come in English, German and Ukrainian.
- **AI pipeline:** a submitted image goes through text recognition, moderation, an explanation, draft tasks and a second model that criticises them.
- **Review:** a curator edits, approves or rejects every draft. Nothing generated is published without that.
- **Graded free answers:** the learner writes a caption or explains the joke in German; a model grades the text against a rubric and gives feedback.
- **Account deletion:** a learner or guest can delete the account and all its data ([what remains](docs/ACCOUNT-DELETION.md)).
- **Takedown:** anyone can report a meme. It is hidden at once, until a curator decides.

## How it works

```mermaid
flowchart TB
    subgraph offline["Offline pipeline (Worker)"]
        submit["Curator submits a meme"] --> queue[("Job queue in PostgreSQL")]
        queue --> image["Fetch and enhance the image"]
        image --> analyse["Vision model: text, scene, safety"]
        analyse --> moderate{"Unsafe?"}
        moderate -- no --> card["Explanation (Meme Card)"]
        card --> tasks["Draft tasks"]
        tasks --> critic["Critic model, at most one revision"]
    end
    moderate -- yes --> rejected["Rejected"]
    critic --> review{"Curator review"}
    review -- reject --> rejected
    review -- "edit, approve and publish" --> game["Game"]

    subgraph runtime["While playing (API)"]
        game --> answer["Learner writes a free answer"]
        answer --> guard{"Tries to instruct the grader?"}
        guard -- yes --> zero["Score 0, no model call"]
        guard -- no --> cache{"Same answer graded before?"}
        cache -- yes --> grade["Score and feedback"]
        cache -- no --> limit["Rate limit per learner"]
        limit --> grader["Grading model"]
        grader --> grade
    end
```

Every chat model call in both parts goes through the same layers: failover, retry and circuit breaker, budget check, trace span. Tasks with a fixed answer are checked without AI.

## What to look at

| Topic | Code | Tests |
|---|---|---|
| **Model routing:** a provider, model and fallback per feature, set in configuration | [`AiRegistration`](src/MemeUp.AI/Routing/AiRegistration.cs), [`FeatureFailoverChatClient`](src/MemeUp.AI/Resilience/FeatureFailoverChatClient.cs) | [routing](tests/MemeUp.AI.Tests/ModelRoutingTests.cs), [resilience](tests/MemeUp.AI.Tests/ResilienceTests.cs) |
| **Budget guard:** reserves the estimated cost before a call and refuses it when the daily cap is spent or the model has no price | [`AiBudgetGate`](src/MemeUp.AI/Budget/AiBudgetGate.cs), [`BudgetGuardChatClient`](src/MemeUp.AI/Budget/BudgetGuardChatClient.cs) | [budget](tests/MemeUp.AI.Tests/BudgetTests.cs) |
| **Pipeline queue:** PostgreSQL with `FOR UPDATE SKIP LOCKED`; runs of a crashed worker go back to the queue | [`PipelineDispatcher`](src/MemeUp.Core/Memes/Pipeline/PipelineDispatcher.cs), [`MemePipeline`](src/MemeUp.Core/Memes/Pipeline/MemePipeline.cs) | [pipeline](tests/MemeUp.Api.Tests/PipelineTests.cs) |
| **Grading guard:** known injection phrases score 0 without a model call; then the cache, then the rate limit | [`AnswerGrader`](src/MemeUp.Core/Grading/AnswerGrader.cs), [`UntrustedText`](src/MemeUp.AI/Safety/UntrustedText.cs) | [free answers](tests/MemeUp.Api.Tests/FreeAnswerTests.cs), [safety](tests/MemeUp.AI.Tests/SafetyTests.cs) |
| **Evals:** 20 written cases, rule checks and a model as judge, run with the pipeline's own prompts for the explanation and the tasks | [`EvalRunner`](evals/MemeUp.Evals/EvalRunner.cs), [`EvalScorer`](evals/MemeUp.Evals/EvalScorer.cs), [golden set](evals/golden-set.jsonl) | [evals](tests/MemeUp.Evals.Tests/EvalTests.cs) |

## Limitations

- **AI quality is not measured with live models.** The tests and, without provider keys, the evals in CI use scripted answers. They check the code around the models, not the quality of the content.
- **Automatic installation is not running yet.** The workflow builds and publishes images; see [deploy](deploy/README.md).
- The repository has only a small set of text-only demo tasks, written by hand, and one meme drawn for the recording above. It contains no memes by other people.
- The grading guard recognises known phrases, not every injection attempt.
- The API and the Worker do not see each other's running calls, so together they can pass a daily cap by the cost of those calls.

## Planned

None of this is built yet: a tutor chat about one meme, a semantic answer cache with pgvector (the database image includes pgvector, the application does not use it), a public page with AI cost and quality, a public page to try the pipeline, automatic collection of memes, an installable web app.

## How it was built

I am a [senior .NET and Angular engineer](https://github.com/DmytroKuzmenko). For ten years I worked on point-of-sale, loyalty and payment systems for a fuel-retail network. I am also learning German myself, so I know the problem MemeUp is about from the learner's side.

I started MemeUp in 2025 as a prototype in the Fast Track programme: an Angular app and an ASP.NET Core API with themes, levels, scoring, a leaderboard and guest play. I built it partly with AI tools and deployed it myself. This repository is the second version. It keeps the game rules and the sign-in from the prototype, adds the AI pipeline, and is my project for practising how to lead software development with AI agents.

**What I did**

- **Product:** the idea, the goal of this version, its scope and priorities.
- **Technical direction:** for example, low-cost models behind [configurable routing](docs/adr/0005-provider-agnostic-model-routing.md), so that no feature depends on one AI vendor.
- **Privacy:** I made [account deletion](docs/ACCOUNT-DELETION.md) a condition for launch and set the [90-day limit for cached grades](https://github.com/DmytroKuzmenko/memeup/issues/103).
- **Operations:** I run the server and decide what is installed on it and what becomes public.

**What the AI did:** [Claude Code](https://claude.com/claude-code) wrote most of the code, tests and documentation in this repository. The commits name it as co-author.

**How the result is checked:** integration tests against a real PostgreSQL, browser tests, and pull requests that say what was tested and what was not. This is a solo project, so there is no second reviewer. That makes it important to go back and look for mistakes, such as [three ways around the daily AI budget](https://github.com/DmytroKuzmenko/memeup/pull/95) or [an API key that could end up in a public report](https://github.com/DmytroKuzmenko/memeup/pull/110). Both are fixed and covered by tests.

Some pull requests from late December 2026 show a failed CI run. GitHub Actions could not start then for billing reasons, so the checks were run locally.

## Run locally

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 24](https://nodejs.org), Docker, and the Aspire CLI (`dotnet tool install -g Aspire.Cli`).

```bash
git clone https://github.com/DmytroKuzmenko/memeup.git
cd memeup
aspire run
```

This starts PostgreSQL, the API, the Pipeline Worker and the Angular app. The Aspire dashboard links to the web app and shows logs, traces and metrics.

No AI key is needed. You can play the demo levels as a guest, or sign in as the local curator (`curator@memeup.local`, password `development-only-password`). A submitted meme then stops at the analysis step with a message that no model is configured.

### Record the demo

```bash
tests/e2e/demo/record.sh
```

This needs Linux, Docker, the .NET 10 SDK and Node.js 24, but no Aspire and no AI key. It starts a throwaway stack with invented accounts, sends the drawn meme through the pipeline and the curator's approval, plays it in a browser and writes `docs/images/demo.gif` and `demo.png`. A [small local server](tests/e2e/demo/model-server.mjs) gives the scripted model answers.

## AI configuration

Not needed for the local start. This section is the reference for connecting real models.

Each AI feature (`MemeAnalysis`, `CardGeneration`, `TaskGeneration`, `Critic`, `AnswerGrading`, `Illustration`) is routed to its own provider and model ([ADR-0005](docs/adr/0005-provider-agnostic-model-routing.md)). OpenAI-compatible endpoints are supported; no model is preset. Without configuration the app still runs; an unconfigured feature only fails when it is used.

```bash
cd src/MemeUp.Api   # same keys for src/MemeUp.Worker
dotnet user-secrets set "AI:Providers:deepseek:Endpoint" "https://api.deepseek.com/v1"
dotnet user-secrets set "AI:Providers:deepseek:ApiKey"   "<key>"
dotnet user-secrets set "AI:Features:TaskGeneration:Provider" "deepseek"
dotnet user-secrets set "AI:Features:TaskGeneration:Model"    "deepseek-chat"
dotnet user-secrets set "AI:Features:TaskGeneration:NativeJsonSchema" "false"   # provider without json_schema support
```

A feature can name a fallback (`AI:Features:TaskGeneration:Fallback:Provider` / `:Model`). Calls are retried on transient errors, protected by a circuit breaker per model, and fail over to the fallback when the primary is down ([ADR-0010](docs/adr/0010-ai-resilience-per-model-target.md)).

Typed answers come from `GetObjectAsync<T>(prompt)`. The JSON schema is generated from `T`; the answer is parsed and validated (DataAnnotations plus the type's own `ISelfValidating` checks); and invalid output is sent back to the model with the list of problems, up to two repair rounds. For providers without `json_schema` support, set `AI:Features:<feature>:NativeJsonSchema=false` and the schema goes into the prompt instead.

Spending is capped before any call is made: a kill switch (`AI:Budget:Enabled`), a daily cap per feature and a total daily cap (default $0.70, about $20 a month). Every call that may be billed is recorded in the `AiUsage` table. When a cap is hit, the API answers with a 503 `ai-unavailable` problem instead of calling the provider.

**Every model needs a price** (`AI:Pricing:Models:<model>`), fallbacks included: a model without one is never called, and the feature answers 503 `ai-unavailable`. A free model, such as a local server, needs an explicit `0`. The numbers below are placeholders; take real ones from your provider's price list.

```bash
dotnet user-secrets set "AI:Pricing:Models:<model>:InputPerMillion"  "1.00"   # example, USD per million tokens
dotnet user-secrets set "AI:Pricing:Models:<model>:OutputPerMillion" "2.00"   # example
dotnet user-secrets set "AI:Pricing:Models:<image model>:PerImage"   "0.05"   # example, USD per image
```

Each call reserves an upper estimate of its cost first, so parallel calls in one process cannot together pass a cap. Chat calls are sent with an output limit of `AI:Budget:MaxOutputTokens` (8192) unless the caller sets one. A call that was cancelled or failed after sending is charged the estimate. The Api and the Worker do not see each other's calls in flight, and a single call may still cross a cap by its own cost.

**Langfuse**: set `Langfuse:PublicKey` and `Langfuse:SecretKey` (optionally `Langfuse:BaseUrl`), and AI spans are also exported to Langfuse over OTLP/HTTP, with the model, tokens, prompt version, failovers and repairs ([ADR-0008](docs/adr/0008-observability-otel-langfuse.md)). Only `MemeUp.AI` spans go there; HTTP and SQL spans stay in the Aspire dashboard or your default OTLP backend.

**Free-Answer grading** (`AnswerGrading`, *Caption It* and *Explain the Joke*): a cheap model grades the Learner's German answer against the Task's rubric (0–100, 60 passes) and gives feedback in their Explanation Language. Before any model call: answers that try to instruct the grader score 0 without a call, and the exact-match cache answers repeats (whitespace and Unicode normalised, case kept; the key is a hash of Task, rubric, prompt version, language and answer, so the Learner's text is not stored; a cached grade expires after 90 days). Only real model calls count against the per-Learner AI rate limit, and if AI is unavailable the attempt stays open ([ADR-0006](docs/adr/0006-tiered-cache-with-pgvector.md)).

The cached feedback and correction come from the model and can repeat the Learner's words.

`Illustration` is the one image feature: it goes to an OpenAI-compatible `/images/generations` endpoint (OpenAI, Together, …) and is priced per image (`AI:Pricing:Models:<model>:PerImage`). It draws Fallback Illustrations; without it, Curators still get a plain typographic version.

In production the same settings come from environment variables (`AI__Providers__deepseek__ApiKey`, …). Every model call emits an OpenTelemetry span with `gen_ai.*` attributes and no message content.

## Repository layout

```
src/
  MemeUp.AppHost/          Aspire orchestration
  MemeUp.ServiceDefaults/  OpenTelemetry, health checks, resilience
  MemeUp.Api/              ASP.NET Core API (vertical slices)
  MemeUp.Worker/           Pipeline worker
  MemeUp.AI/               Model routing, budgets, prompts, guardrails
  web/                     Angular app
prompts/                   Versioned prompts
evals/                     Golden Set and eval harness
tests/                     .NET and Playwright tests
deploy/                    Images, compose file, install script
docs/                      PRD and ADRs
```

## Docs

- [Product requirements](docs/PRD.md): the goal for v1, not the current state
- [Domain language](CONTEXT.md)
- [What account deletion removes](docs/ACCOUNT-DELETION.md)
- [Architecture decisions](docs/adr)

## Stack

.NET 10 · ASP.NET Core · EF Core · PostgreSQL · .NET Aspire · Microsoft.Extensions.AI · Angular · Tailwind · OpenTelemetry · Langfuse · GitHub Actions · Docker

## License

[AGPL-3.0](LICENSE)
