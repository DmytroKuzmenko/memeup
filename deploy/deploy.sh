#!/usr/bin/env bash
# Server-side deploy entry point for memeup.de.
#
# Installed as the *forced command* of a dedicated SSH key in ~/.ssh/authorized_keys:
#   command="~/apps/memeup/deploy.sh",no-pty,no-port-forwarding,no-agent-forwarding,no-X11-forwarding ssh-ed25519 …
# so CI can run exactly this script and nothing else. The requested action arrives in SSH_ORIGINAL_COMMAND:
#   deploy <git-sha>   pull and start that image tag (a short-lived GHCR token is read from stdin)
#   rollback           start the previously deployed tag again
#   status             show the running tag and containers
set -euo pipefail

APP_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$APP_DIR"
read -r -a ARGS <<<"${SSH_ORIGINAL_COMMAND:-${*:-status}}"
ACTION="${ARGS[0]:-status}"

log() { printf '[deploy %s] %s\n' "$(date -u +%H:%M:%S)" "$*"; }

up() {
  local tag="$1" pull="${2:-pull}"
  # Rollback reuses images already on the host (no registry login then).
  [[ "$pull" == pull ]] && MEMEUP_TAG="$tag" docker compose pull --quiet
  MEMEUP_TAG="$tag" docker compose up -d --remove-orphans --wait --wait-timeout 180 api web worker
  # The migrations container has run to completion by now (api depends on it); keep the logs, drop the box.
  smoke_test
  [[ -f current-tag ]] && cp current-tag previous-tag
  echo "$tag" > current-tag
  log "running $tag"
  docker image prune --force --filter "label!=keep" --filter "until=168h" >/dev/null || true
}

# Ask the API through Traefik, exactly as a browser would reach it (SNI memeup.de, origin IP).
smoke_test() {
  for _ in $(seq 1 30); do
    if curl -fsS --resolve memeup.de:443:127.0.0.1 -k https://memeup.de/api/info >/dev/null; then
      log "smoke test passed"
      return 0
    fi
    sleep 2
  done
  log "smoke test FAILED"
  docker compose logs --tail 50 api migrations >&2
  return 1
}

case "$ACTION" in
  deploy)
    TAG="${ARGS[1]:-}"
    [[ "$TAG" =~ ^[0-9a-f]{40}$ ]] || { echo "usage: deploy <40-char git sha>" >&2; exit 2; }
    # Registry token on stdin, never on the command line or on disk beyond this run.
    TOKEN="$(head -c 4096)"
    [[ -n "$TOKEN" ]] || { echo "GHCR token expected on stdin" >&2; exit 2; }
    export DOCKER_CONFIG="$APP_DIR/.docker"
    trap 'docker logout ghcr.io >/dev/null 2>&1 || true; rm -rf "$DOCKER_CONFIG"' EXIT
    printf '%s' "$TOKEN" | docker login ghcr.io -u deploy --password-stdin >/dev/null
    log "deploying $TAG"
    up "$TAG"
    ;;
  rollback)
    [[ -f previous-tag ]] || { echo "no previous deployment" >&2; exit 1; }
    up "$(cat previous-tag)" no-pull
    ;;
  status)
    echo "tag: $(cat current-tag 2>/dev/null || echo none)"
    MEMEUP_TAG="$(cat current-tag 2>/dev/null || echo none)" docker compose ps --format 'table {{.Service}}\t{{.Status}}'
    ;;
  *)
    echo "unknown action: $ACTION (deploy <sha> | rollback | status)" >&2
    exit 2
    ;;
esac
