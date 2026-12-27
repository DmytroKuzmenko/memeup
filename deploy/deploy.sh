#!/usr/bin/env bash
# Server-side release agent for memeup.de. The server pulls; CI never connects to it.
#
#   deploy.sh auto          pull :main; if it is a new revision, deploy it (written to be run by cron)
#   deploy.sh deploy <sha>  deploy a specific commit's images
#   deploy.sh rollback      start the previously deployed revision again
#   deploy.sh status        show the running revision and containers
#
# The server needs read access to the images on GHCR. They carry their commit in the
# org.opencontainers.image.revision label.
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

# Two halves, because Traefik refuses requests that do not come from Cloudflare, this host included:
# the API answers on its own address, and Traefik has a working route for both the API and the web app.
# Neither leaves the host. 403 is the expected answer; 200 means MEMEUP_ALLOWED_SOURCES opened the routes.
# A missing route or an invalid middleware gives 404.
smoke_test() {
  for _ in $(seq 1 "${SMOKE_ATTEMPTS:-30}"); do
    api_answers && route_exists /api/info && route_exists / && return 0
    sleep 2
  done
  return 1
}

api_answers() {
  local id ip
  id="$(MEMEUP_TAG="${tag:-$(current)}" docker compose ps -q api)" && [[ -n "$id" ]] || return 1
  ip="$(docker inspect --format '{{ .NetworkSettings.Networks.web.IPAddress }}' "$id")" && [[ -n "$ip" ]] || return 1
  curl -fsS --max-time 5 "http://$ip:8080/api/info" >/dev/null 2>&1
}

route_exists() {
  local code
  code="$(curl -sS --max-time 5 -o /dev/null -w '%{http_code}' --resolve memeup.de:443:127.0.0.1 -k "https://memeup.de$1" 2>/dev/null)" || return 1
  [[ "$code" == 403 || "$code" == 200 ]]
}

case "$ACTION" in
  auto)
    # One run at a time; the next cron run may start before this one ends.
    exec 9>"$APP_DIR/.deploy.lock"
    flock -n 9 || exit 0
    pull_tag main
    revision="$(docker image inspect --format '{{ index .Config.Labels "org.opencontainers.image.revision" }}' "$REGISTRY/memeup-api:main")"
    [[ "$revision" =~ ^[0-9a-f]{40}$ ]] || { log "no revision label on :main"; exit 1; }
    [[ "$revision" == "$(current)" ]] && exit 0
    [[ "$revision" == "$(cat failed-tag 2>/dev/null)" ]] && exit 0 # do not retry a known-bad release on every run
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
