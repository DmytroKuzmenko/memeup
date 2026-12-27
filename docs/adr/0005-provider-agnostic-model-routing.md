# Provider-agnostic model routing with cheap models by default

> **Current state:** routing, budgets and failover are built. The Tutor and embeddings are not, image enhancement uses no model, and no default model is preset.

To stay within a small budget, each AI feature (vision analysis, Meme Card generation, Task generation, critic, Tutor, grading, embeddings, image enhancement and illustration) is mapped to a model in configuration. The default is cheap OpenAI-compatible models (e.g. DeepSeek, via direct endpoints or OpenRouter), with stronger or vision-capable models only where needed. Calls go through `Microsoft.Extensions.AI` `IChatClient` with Polly retries, a circuit breaker and a fallback provider per feature. A per-feature daily spend cap and a global kill switch sit in the same pipeline. A single-vendor SDK was rejected: once several providers are mixed for cost, the abstraction pays for itself.

## Consequences

Model quality differs by provider, so a model swap must pass an Eval Run (see ADR-0007).
