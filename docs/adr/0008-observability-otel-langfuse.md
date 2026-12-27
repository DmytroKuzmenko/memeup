# OpenTelemetry gen_ai traces to Langfuse Cloud, plus public AI Insights

> **Current state:** traces and the optional Langfuse export are built; the AI Insights page is not built yet.

AI calls emit OpenTelemetry spans with `gen_ai.*` semantic conventions (model, tokens, cost, Prompt Version, cache tier). Locally they show in the Aspire dashboard; in production they are exported over OTLP to **Langfuse Cloud** (free tier). Self-hosted Langfuse was rejected because it needs ClickHouse and more resources than the VPS has. Using OTLP keeps the backend swappable. Visitors cannot log into Langfuse, so a public **AI Insights** page in the app shows aggregated cost, latency, cache hit rate and Eval Run scores.
