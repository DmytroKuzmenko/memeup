#!/usr/bin/env bash
# Server-side release agent for memeup.de. The server pulls; CI never connects to it.
#
#   deploy.sh auto          pull :main; if it is a new revision, deploy it (run from cron every 2 minutes)
#   deploy.sh deploy <sha>  deploy a specific commit's images
#   deploy.sh rollback      start the previously deployed revision again
#   deploy.sh status        show the running revision and containers
#
# Images are public on GHCR and carry their commit in the org.opencontainers.image.revision label.
set -euo pipefail

APP_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$APP_DIR"
REGISTRY=ghcr.io/dmytrokuzmenko
IMAGES=(api worker migrations web)
ACTION="${1:-status}"

log() { printf '%s [deploy] %s\n' "$(date -u +%FT%TZ)" "$*"; }

current() { cat current-tag 2>/dev/null || echo none; }

pull_tag() {
  local tag="$1"
  for name in "${IMAGES[@]}"; do docker pull --quiet "$REGISTRY/memeup-$name:$tag" >/dev/null; done
}

up() {
  local tag="$1"
  log "starting $tag"
  MEMEUP_TAG="$tag" docker compose up -d --remove-orphans --wait --wait-timeout 180 api web worker
  if ! smoke_test; then
    log "smoke test FAILED for $tag"
    docker compose logs --tail 50 api migrations >&2 || true
    if [[ -f current-tag && "$(current)" != "$tag" ]]; then
      log "restoring $(current)"
      MEMEUP_TAG="$(current)" docker compose up -d --remove-orphans --wait --wait-timeout 180 api web worker || true
    fi
    return 1
  fi
  if [[ -f current-tag && "$(current)" != "$tag" ]]; then cp current-tag previous-tag; fi
  echo "$tag" > current-tag
  log "running $tag"
  docker image prune --force --filter "until=168h" >/dev/null || true
}

# Ask the API through Traefik exactly as a browser reaches it (SNI memeup.de) without leaving the host.
smoke_test() {
  for _ in $(seq 1 30); do
    curl -fsS --resolve memeup.de:443:127.0.0.1 -k https://memeup.de/api/info >/dev/null 2>&1 && return 0
    sleep 2
  done
  return 1
}

case "$ACTION" in
  auto)
    # One run at a time; cron fires every 2 minutes.
    exec 9>"$APP_DIR/.deploy.lock"
    flock -n 9 || exit 0
    pull_tag main
    revision="$(docker image inspect --format '{{ index .Config.Labels "org.opencontainers.image.revision" }}' "$REGISTRY/memeup-api:main")"
    [[ "$revision" =~ ^[0-9a-f]{40}$ ]] || { log "no revision label on :main"; exit 1; }
    [[ "$revision" == "$(current)" ]] && exit 0
    [[ "$revision" == "$(cat failed-tag 2>/dev/null)" ]] && exit 0 # do not retry a known-bad release every 2 minutes
    log "new revision $revision (running $(current))"
    pull_tag "$revision"
    if up "$revision"; then rm -f failed-tag; else echo "$revision" > failed-tag; exit 1; fi
    ;;
  deploy)
    TAG="${2:-}"
    [[ "$TAG" =~ ^[0-9a-f]{40}$ ]] || { echo "usage: deploy <40-char git sha>" >&2; exit 2; }
    pull_tag "$TAG"
    up "$TAG"
    ;;
  rollback)
    [[ -f previous-tag ]] || { echo "no previous deployment" >&2; exit 1; }
    pull_tag "$(cat previous-tag)"
    up "$(cat previous-tag)"
    ;;
  status)
    echo "running: $(current)"
    [[ -f failed-tag ]] && echo "last failed: $(cat failed-tag)"
    MEMEUP_TAG="$(current)" docker compose ps --format 'table {{.Service}}\t{{.Status}}'
    ;;
  *)
    echo "usage: deploy.sh auto | deploy <sha> | rollback | status" >&2
    exit 2
    ;;
esac
