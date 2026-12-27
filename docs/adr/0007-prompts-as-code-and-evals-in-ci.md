# Prompts as code, evaluated in CI against a Golden Set

> **Current state:** the harness and 20 cases are built. Without provider keys, CI runs use scripted answers and do not measure quality. Curator edits are stored but not yet turned into Golden Set cases.

Prompts live in `prompts/` as versioned files. Every AI call records its Prompt Version in traces. A Golden Set of 20–30 reviewed Memes (including adversarial prompt-injection Memes) is scored by rule checks plus LLM-as-judge. Eval Runs run in CI **only on PRs that change `prompts/` or model configuration**, with a spend limit, and the quality, cost and latency report is posted as a PR comment. Running evals on every PR was rejected on cost. Running none was rejected because cheap models degrade content silently. Curator edits in the Review Queue are captured as new Golden Set cases.
