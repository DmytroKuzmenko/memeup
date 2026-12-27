#!/usr/bin/env bash
# Compares the address list in compose.yml with the ranges Cloudflare publishes now.
# Exit code: 0 same, 1 different ("<" only in compose.yml, ">" only at Cloudflare), 2 the list could not be fetched.
set -euo pipefail
cd "$(dirname "$0")"

ours="$(sed -n '/^x-proxy-ranges:/,/}"$/p' compose.yml | grep -oE '[0-9a-f.:]+/[0-9]+' | sort)"
v4="$(curl -fsS --max-time 20 https://www.cloudflare.com/ips-v4)" || exit 2
v6="$(curl -fsS --max-time 20 https://www.cloudflare.com/ips-v6)" || exit 2
published="$(printf '%s\n%s\n' "$v4" "$v6" | sed '/^$/d' | sort)"
# An error page instead of a list must not read as "everything changed".
if grep -qvE '^[0-9a-f.:]+/[0-9]+$' <<<"$published"; then echo "unexpected answer from Cloudflare" >&2; exit 2; fi

if diff <(echo "$ours") <(echo "$published"); then
  echo "compose.yml matches Cloudflare's published ranges ($(wc -l <<<"$ours") entries)"
else
  exit 1
fi
