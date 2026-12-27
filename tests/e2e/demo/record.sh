#!/usr/bin/env bash
# Records docs/images/demo.gif and demo.png again: tests/e2e/demo/record.sh
#
# Starts a throwaway stack (PostgreSQL in Docker, API, Worker, web app) with scripted model answers, plays one level in a
# browser from the Playwright image, and removes everything afterwards. No provider keys, no model calls.
# Needs: Linux, Docker, .NET 10 SDK, Node.js 24, and the four ports below on localhost.
set -euo pipefail

DB_PORT=55433 API_PORT=5181 WEB_PORT=4201 MODEL_PORT=5191
repo="$(cd "$(dirname "$0")/../../.." && pwd)"
work="$(mktemp -d)"
db="memeup-demo-db-$$"
pids=()

finish() {
  local code=$?
  for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
  wait 2>/dev/null || true
  docker rm --force --volumes "$db" >/dev/null 2>&1 || true
  if ((code == 0)); then rm -rf "$work"; else echo "Failed. Logs and frames: $work" >&2; fi
}
trap finish EXIT
trap 'exit 130' INT TERM

wait_for() { # <name> <url> <pid>
  for _ in $(seq 120); do
    curl -fsS -o /dev/null "$2" 2>/dev/null && return 0
    kill -0 "$3" 2>/dev/null || break
    sleep 1
  done
  echo "$1 did not start" >&2
  return 1
}

for port in $DB_PORT $API_PORT $WEB_PORT $MODEL_PORT; do
  if (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null; then echo "Port $port is in use" >&2; exit 1; fi
done

# The caller's own AI settings must not reach the demo: it never calls a real model. They can come from the environment
# (removed here, because the build already starts the API once for its OpenAPI document) and from dotnet user-secrets
# (hidden by the other HOME in host()).
unset APPDATA
while IFS= read -r name; do unset "$name"; done < <(compgen -e | grep -E '^(AI|Langfuse)__' || true)

echo "Building"
(cd "$repo/tests/e2e" && npm ci) >"$work/npm-e2e.log" 2>&1 &
npm_e2e=$!
(cd "$repo/src/web" && npm ci) >"$work/npm-web.log" 2>&1 &
npm_web=$!
for project in MigrationService Api Worker; do
  dotnet build "$repo/src/MemeUp.$project" >>"$work/build.log" 2>&1
done
wait $npm_e2e
wait $npm_web

echo "Starting"
docker run --detach --name "$db" -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=memeup \
  -p "127.0.0.1:$DB_PORT:5432" "${DEMO_POSTGRES_IMAGE:-pgvector/pgvector:pg17}" >/dev/null
for _ in $(seq 60); do
  docker exec "$db" pg_isready -h localhost -U postgres >/dev/null 2>&1 && break
  sleep 1
done

export ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development
export ConnectionStrings__memeup="Host=127.0.0.1;Port=$DB_PORT;Database=memeup;Username=postgres;Password=postgres"
export Media__RootPath="$work/media"
settings=("AI__Providers__demo__Endpoint=http://127.0.0.1:$MODEL_PORT/v1" "AI__Providers__demo__ApiKey=not-a-key")
for route in MemeAnalysis:demo-analysis CardGeneration:demo-card TaskGeneration:demo-tasks Critic:demo-critic AnswerGrading:demo-grader; do
  model="${route#*:}"
  settings+=("AI__Features__${route%%:*}__Provider=demo" "AI__Features__${route%%:*}__Model=$model")
  settings+=("AI__Pricing__Models__${model}__InputPerMillion=0" "AI__Pricing__Models__${model}__OutputPerMillion=0")
done

host() { # <project> [arguments]: the built program itself, so that stopping it stops everything
  cd "$repo/src/MemeUp.$1" && exec env HOME="$work" "${settings[@]}" dotnet "bin/Debug/net10.0/MemeUp.$1.dll" "${@:2}"
}

node "$repo/tests/e2e/demo/model-server.mjs" $MODEL_PORT >"$work/models.log" 2>&1 &
pids+=($!)
(host MigrationService) >"$work/migrations.log" 2>&1
(host Worker) >"$work/worker.log" 2>&1 &
pids+=($!)
(host Api --urls "http://127.0.0.1:$API_PORT") >"$work/api.log" 2>&1 &
pids+=($!)
api=$!
(cd "$repo/src/web" && services__api__http__0="http://127.0.0.1:$API_PORT" exec node node_modules/@angular/cli/bin/ng.js \
  serve --host 127.0.0.1 --port $WEB_PORT --proxy-config proxy.conf.mjs) >"$work/web.log" 2>&1 &
pids+=($!)
web=$!
wait_for API "http://127.0.0.1:$API_PORT/health" $api
wait_for "Web app" "http://127.0.0.1:$WEB_PORT" $web

echo "Recording"
playwright="$(node -p "require('$repo/tests/e2e/package.json').devDependencies['@playwright/test']")"
mkdir "$work/frames"
docker run --rm --init --ipc=host --network host --user "$(id -u):$(id -g)" -e HOME=/tmp \
  -e DEMO_URL="http://127.0.0.1:$WEB_PORT" -e DEMO_OUT=/frames -e FONTCONFIG_FILE=/e2e/demo/fonts.conf \
  -v "$repo/tests/e2e:/e2e:ro" -v "$work/frames:/frames" \
  -v "$repo/src/MemeUp.Core/Assets/Fonts/Anton-Regular.ttf:/font.ttf:ro" \
  -w /e2e "mcr.microsoft.com/playwright:v$playwright-noble" node demo/record.mjs

mkdir -p "$repo/docs/images"
node "$repo/tests/e2e/demo/make-gif.mjs" "$work/frames" "$repo/docs/images"
