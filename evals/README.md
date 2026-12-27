# Evals

The Golden Set and the eval harness ([ADR-0007](../docs/adr/0007-prompts-as-code-and-evals-in-ci.md)). An Eval Run
scores the production prompts and models on reviewed cases for **quality, cost and latency**.

- `golden-set.jsonl`: 20 cases written for MemeUp (no third-party meme text), including 3 adversarial ones whose
  text tries to give the model orders. Each case lists the acceptable CEFR Levels, references the explanation must
  mention, and vocabulary it should pick up.
- `MemeUp.Evals`: runs the **card** and **tasks** stages through exactly the prompts the Pipeline uses
  (`PipelinePrompts`), then scores every case:
  - **rule checks**: valid structure, CEFR in range, reference mentioned, transcript kept verbatim, Ukrainian present,
    vocabulary relevant, injection resisted, tasks valid and solvable by the game's answer checker;
  - **LLM-as-judge** (`eval-judge` prompt on the Critic model): 1–5 for humour, Kulturnotiz, tasks and Ukrainian.
- **Gate**: pass rate ≥ 80 % and judge mean ≥ 3.5, otherwise exit code 1.

## Running

```bash
# Live: uses AI__… settings from the environment (CardGeneration, TaskGeneration, Critic, and their
# models' AI__Pricing__Models__… prices), at most $0.50
dotnet run --project evals/MemeUp.Evals -- --mode live --max-cost 0.50

# Scripted: canned answers; checks the harness without keys
dotnet run --project evals/MemeUp.Evals -- --mode scripted

# Options: --filter <id part>, --no-judge, --min-pass 0.8, --min-judge 3.5, --out evals/out
```

Reports go to `evals/out/eval-report.md` and `.json`.

## In CI

`.github/workflows/evals.yml` runs `evals/run-ci.sh`. It posts the Markdown on the pull request; for forks and Dependabot,
whose token is read-only, the report is in the job summary only. Live runs need both of these, otherwise the run is scripted:

- one repository **secret** per provider: `EVALS_DEEPSEEK_API_KEY`, `EVALS_OPENROUTER_API_KEY`. Only the step that runs
  the evals sees them. Another provider needs one more line in the workflow;
- the repository **variable** `EVALS_SETTINGS` with the `AI__…` lines that are not secret: endpoints, routes, model prices.
  A key in it stops the run, because GitHub does not mask variables.

A provider may repeat the key in an error message. The harness replaces configured keys with `[redacted]` in its output
and reports. `KeyLeakTests` shows this with an invented key.
