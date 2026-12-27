# Deploy

The production setup for memeup.de: one server with Docker Compose behind Traefik, with Cloudflare in front.

> **Current state:** the Release workflow builds and publishes images. Automatic installation is not running yet.

```
Cloudflare ──TLS──▶ Traefik (shared, network "web", static origin certificate for memeup.de)
                     ├── memeup.de/api/*, /media/*  → api
                     └── memeup.de/*                → web (nginx, static Angular build)
api / worker / migrations ──▶ db (pgvector/pgvector:pg17, network "internal")
```

## Building images

1. A push to `main` runs **CI**.
2. When CI is green, **Release** (`.github/workflows/release.yml`) builds four images and pushes them to GHCR, tagged `:<commit-sha>` and `:main`: `memeup-api`, `memeup-worker`, `memeup-migrations`, `memeup-web`. Each carries its commit in the `org.opencontainers.image.revision` label.

CI does not connect to the server.

## Installing a release

`deploy.sh` runs on the server and pulls the images, so the server needs read access to them. `deploy.sh deploy <sha>` installs one commit:

1. Migrations run first, then the API, the Worker and the web app start.
2. A smoke test calls the API through Traefik.
3. If the smoke test fails, the script starts the previous revision again. Database migrations are not undone.

`deploy.sh auto` is written to be run by cron. It pulls `:main`, installs it if the revision is new, and does not retry a revision that failed. This is the part that is not running yet:

```cron
*/2 * * * * /path/to/memeup/deploy.sh auto >> /path/to/memeup/deploy.log 2>&1
```

## Files on the server

One directory, owned by a user who may use Docker:

| File | Purpose |
|---|---|
| `compose.yml`, `deploy.sh` | copied from this folder (update them by hand when they change) |
| `.env` (mode 600) | `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `SEED_DEMO_CONTENT`, optional `CURATOR_EMAIL` / `CURATOR_PASSWORD`; AI settings as `AI__…` (e.g. `AI__Providers__deepseek__ApiKey`), including a price `AI__Pricing__Models__…` for every model used (without it the model is not called), and `Langfuse__PublicKey` / `Langfuse__SecretKey`. The whole file is passed to the .NET containers |
| `current-tag`, `previous-tag`, `failed-tag` | written by `deploy.sh` |
| `deploy.log` | output of the cron runs |

## Operating

Run in that directory:

```bash
./deploy.sh status
./deploy.sh rollback
./deploy.sh deploy <sha>
```
