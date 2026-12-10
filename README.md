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

## Docs

- [Product requirements](docs/PRD.md)
- [Domain language](CONTEXT.md)
- [Architecture decisions](docs/adr)

## Stack

.NET 10 · ASP.NET Core · EF Core · PostgreSQL + pgvector · .NET Aspire · Microsoft.Extensions.AI · Angular PWA · Tailwind · OpenTelemetry · Langfuse · GitHub Actions · Docker

## License

[AGPL-3.0](LICENSE)
