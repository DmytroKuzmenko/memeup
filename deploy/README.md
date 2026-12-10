# Deploy

memeup.de runs on a single Hetzner VPS with Docker Compose behind Traefik, with Cloudflare in front.

```
Cloudflare ──TLS──▶ Traefik (shared, network "web", static origin certificate for memeup.de)
                     ├── memeup.de/api/*, /media/*  → api
                     └── memeup.de/*                → web (nginx, static Angular build)
api / worker / migrations ──▶ db (pgvector/pgvector:pg17, network "internal")
```

## How a release happens

1. A push to `main` runs **CI**.
2. When CI is green, **Release** (`.github/workflows/release.yml`) builds four images and pushes them to GHCR, tagged with the commit SHA: `memeup-api`, `memeup-worker`, `memeup-migrations`, `memeup-web`.
3. The deploy job connects over SSH with a key that the server restricts to `deploy.sh` (an `authorized_keys` forced command). It sends `deploy <sha>` and passes the job's short-lived GHCR token on stdin.
4. `deploy.sh` pulls the images and runs `docker compose up`: migrations first, then the API and Worker. It finishes with a smoke test through Traefik and remembers the previous tag for `rollback`.

GitHub stores no long-lived registry credentials and no shell access. The key can run `deploy`, `rollback` and `status`, and nothing else.

## Server layout

`~/apps/memeup` of the deploy user, who is in the `docker` group:

| File | Purpose |
|---|---|
| `compose.yml`, `deploy.sh` | copied from this folder |
| `.env` (mode 600) | `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `SEED_DEMO_CONTENT`, optional `CURATOR_EMAIL` / `CURATOR_PASSWORD` |
| `current-tag`, `previous-tag` | written by `deploy.sh` |

The GitHub environment `production` holds `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY` and `DEPLOY_KNOWN_HOSTS`.

## Operating

```bash
~/apps/memeup/deploy.sh status     # on the server
~/apps/memeup/deploy.sh rollback
```
