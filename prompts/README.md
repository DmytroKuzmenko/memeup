# Prompts

Prompts are code ([ADR-0007](../docs/adr/0007-prompts-as-code-and-evals-in-ci.md)). Every file here is embedded into
`MemeUp.AI`, and every model call records the exact prompt it used (`id@version#hash`) on its trace span and in the
`AiUsage` table.

## Format

```markdown
---
id: meme-card          # stable identifier, used in code
version: 1             # bump on every change
feature: CardGeneration
description: …
---

## System
…

## User
… {{placeholder}} …
```

Rendering is strict: a missing or unknown `{{placeholder}}` is an error, never an empty slot.

## Changing a prompt

1. Edit the file and **bump `version`**.
2. Update the lock: `UPDATE_PROMPT_LOCK=1 dotnet test tests/MemeUp.AI.Tests --filter PromptLock`.
3. Commit both. CI fails if a prompt's content changes without a version bump, or if the lock is stale.
   Changes here also trigger an Eval Run (ADR-0007).
