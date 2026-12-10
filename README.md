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
- [Architecture decisions](docs/adr)

## Stack

.NET 10 · ASP.NET Core · EF Core · PostgreSQL + pgvector · .NET Aspire · Microsoft.Extensions.AI · Angular PWA · Tailwind · OpenTelemetry · Langfuse · GitHub Actions · Docker

## License

[AGPL-3.0](LICENSE)
