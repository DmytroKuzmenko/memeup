#!/usr/bin/env bash
# The Eval Run in CI (.github/workflows/evals.yml). Usage: evals/run-ci.sh [options for MemeUp.Evals]
#
#   EVALS_SETTINGS                  AI__Name=value lines without keys: endpoints, routes, prices
#   AI__Providers__<name>__ApiKey   one key per provider; an empty one means "not configured"
#
# Live needs the settings and at least one key. Otherwise the run uses scripted models: it checks the plumbing, not
# quality. Messages name a line number or a provider, never a value.
set -euo pipefail

mapfile -t key_names < <(compgen -e | grep -E '^AI__Providers__[A-Za-z0-9_]+__ApiKey$' || true)
keys=0
for name in "${key_names[@]}"; do
  if [[ -n "${!name}" ]]; then keys=$((keys + 1)); else unset "$name"; fi
done

settings=()
number=0
while IFS= read -r line; do
  number=$((number + 1))
  line="${line%$'\r'}"
  [[ -z "$line" || "$line" == \#* ]] && continue
  if [[ ! "$line" =~ ^AI__[^=[:space:]]+= ]]; then
    echo "::error::EVALS_SETTINGS line $number is not AI__Name=value"
    exit 1
  fi
  if [[ "${line%%=*}" =~ [Kk][Ee][Yy]$ ]]; then
    echo "::error::EVALS_SETTINGS line $number is a key. Repository variables are not masked: make it a secret and replace the key."
    exit 1
  fi
  settings+=("$line")
done <<<"${EVALS_SETTINGS:-}"

if ((keys > 0 && ${#settings[@]} > 0)); then
  mode=live
else
  mode=scripted
  settings=()
  for name in "${key_names[@]}"; do unset "$name"; done
fi
echo "Eval mode: $mode ($keys provider keys)"

# env, not export: names with a model in them (AI__Pricing__Models__deepseek-chat__…) are not valid shell names.
exec env "${settings[@]}" dotnet run --project evals/MemeUp.Evals -c "${EVALS_CONFIGURATION:-Release}" --no-build -- --mode "$mode" "$@"
