# AI resilience: one pipeline per model target, our own failover

Model calls are slow, rate-limited and sometimes down, and cheap providers more so. Each model target
(provider + model) gets one Polly pipeline shared by every feature that uses it: retry with jittered
backoff on transient errors (408/409/429/5xx, timeouts, connection failures), a circuit breaker, and a
60 s attempt timeout. If a feature's primary target still fails, it **fails over** to its configured
fallback target. Streaming fails over only before the first token reaches the caller.

## Consequences

- **The OpenAI SDK's built-in retries are disabled.** Two retry layers multiply into long, opaque waits,
  and the SDK's retries are invisible to our circuit breaker and traces.
- **ServiceDefaults' standard HTTP resilience handler is removed** for provider clients. Its 10 s attempt
  timeout cuts off normal completions.
- **Failover is our own ~50-line client**, not `Microsoft.Extensions.AI.OrderedFailoverChatClient`. That
  class is sealed and still experimental (MEAI001), and this code path is too central to depend on an API
  that may change.
- Every attempt, retry and fallback is its own `gen_ai` span under a per-feature span. A failover adds a
  `memeup.ai.failover` event, so traces show which model actually answered and why.
