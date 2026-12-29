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
2. A smoke test calls the API on its container address and checks that Traefik has a route for the API and the web app. Traefik answers it with 403, because the server itself is not Cloudflare (see below).
3. If the smoke test fails, the script starts the previous revision again. Database migrations are not undone.

`deploy.sh auto` is written to be run by cron. It pulls `:main`, installs it if the revision is new, and does not retry a revision that failed. This is the part that is not running yet:

```cron
*/2 * * * * /path/to/memeup/deploy.sh auto >> /path/to/memeup/deploy.log 2>&1
```

## Files on the server

One directory, owned by a user who may use Docker:

| File | Purpose |
|---|---|
| `compose.yml`, `deploy.sh` | copied from this folder (update them by hand when they change, both at once: the smoke test and the routes belong together) |
| `.env` (mode 600) | `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `SEED_DEMO_CONTENT`, optional `CURATOR_EMAIL` / `CURATOR_PASSWORD`; AI settings as `AI__…` (e.g. `AI__Providers__deepseek__ApiKey`), including a price `AI__Pricing__Models__…` for every model used (without it the model is not called), and `Langfuse__PublicKey` / `Langfuse__SecretKey`. The whole file is passed to the .NET containers |
| `current-tag`, `previous-tag`, `failed-tag` | written by `deploy.sh` |
| `deploy.log` | output of the cron runs |

## Legal pages

`/impressum` and `/datenschutz` show the operator's details from `.env`. They are not in the repository, and anything not set is left out of the pages:

```bash
Legal__OperatorName=…
Legal__Email=…
Legal__Address=…            # postal address in one line
Legal__HostingProvider=…    # company and address
```

Apply a change with `MEMEUP_TAG="$(cat current-tag)" docker compose up -d --no-deps api`.

- **Without `Legal__Address` the Impressum is incomplete.** German law (§ 5 DDG, § 18 MStV) asks for a postal address where the operator can be reached. Set it before the site is promoted.
- The address in `Legal__Email` must really receive mail: Learners use it to exercise their rights.
- The privacy page names the AI hosts that grade free answers and Langfuse by itself, from the `AI__…` and `Langfuse__…` settings. Before adding a provider, check its data processing terms and where it processes data.
- The page states that the web server logs no IP addresses (`src/web/nginx.conf`). An access log in Traefik would make that untrue.

## Only Cloudflare reaches the site

The API takes the visitor's address from `CF-Connecting-IP`, so a client that reached the server directly could invent one. Traefik therefore answers 403 to every request for memeup.de that does not come from [Cloudflare's published ranges](https://www.cloudflare.com/ips/). The list is in `compose.yml` and applies to MemeUp's routes only; other sites behind the same Traefik are not affected. `ProxyOnlyTests` checks it against a real Traefik.

- **IPv6.** If Traefik's Docker network has no IPv6, Docker shows every IPv6 client as the network's gateway, so all of them get 403, Cloudflare included. Cloudflare must then reach the server over IPv4: the DNS record of memeup.de needs an `A` record and no `AAAA`. Do not add the gateway to the list; that would let everyone in over IPv6.
- **Health checks** run inside the containers or use their own addresses. They do not pass through Traefik.
- **What it does not stop.** Another Cloudflare customer can point their own zone at this server. Cloudflare still sets `CF-Connecting-IP` itself in that case.

**First installation:** check the DNS record, copy `compose.yml` and `deploy.sh`, start the current revision again (the command below without the first line), then open `memeup.de` from outside. The smoke test cannot see whether Cloudflare gets through.

**Undo**, in the server directory. It takes a few seconds and needs no image pull:

```bash
printf '\nMEMEUP_ALLOWED_SOURCES=0.0.0.0/0,::/0\n' >> .env
MEMEUP_TAG="$(cat current-tag)" docker compose up -d --no-deps api web
```

Remove the line and run the second command again to close the routes.

**Keeping the list current:** Cloudflare changes it rarely and announces it. Run `deploy/check-proxy-ranges.sh` in the repository before each copy of `compose.yml` to the server, and when visitors report 403. If it shows a difference, update `compose.yml` through a pull request.

## Operating

Run in that directory:

```bash
./deploy.sh status
./deploy.sh rollback
./deploy.sh deploy <sha>
```
