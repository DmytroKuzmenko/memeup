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
2. When CI is green, **Release** (`.github/workflows/release.yml`) builds four public images on GHCR, tagged `:<commit-sha>` and `:main`: `memeup-api`, `memeup-worker`, `memeup-migrations`, `memeup-web`. Each carries its commit in the `org.opencontainers.image.revision` label.
3. On the server, cron runs `deploy.sh auto` every 2 minutes. It pulls `:main`, and if the revision is new, deploys that commit's images. Migrations run first, then the API and Worker; a smoke test goes through Traefik.
4. If the smoke test fails, the previous revision is started again and the failed revision is not retried.

**CI never connects to the server.** The server's SSH port stays closed to the internet, and no credentials for the server exist outside it.

## Server layout

`~/apps/memeup` of a user in the `docker` group:

| File | Purpose |
|---|---|
| `compose.yml`, `deploy.sh` | copied from this folder (update them by hand when they change) |
| `.env` (mode 600) | `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `SEED_DEMO_CONTENT`, optional `CURATOR_EMAIL` / `CURATOR_PASSWORD`; AI settings as `AI__…` (e.g. `AI__Providers__deepseek__ApiKey`), including a price `AI__Pricing__Models__…` for every model used (without it the model is not called), and `Langfuse__PublicKey` / `Langfuse__SecretKey`. The whole file is passed to the .NET containers |
| `current-tag`, `previous-tag`, `failed-tag` | written by `deploy.sh` |
| `deploy.log` | output of the cron runs |

```cron
*/2 * * * * $HOME/apps/memeup/deploy.sh auto >> $HOME/apps/memeup/deploy.log 2>&1
```

## Operating

```bash
~/apps/memeup/deploy.sh status
~/apps/memeup/deploy.sh rollback
~/apps/memeup/deploy.sh deploy <sha>
tail -f ~/apps/memeup/deploy.log
```
