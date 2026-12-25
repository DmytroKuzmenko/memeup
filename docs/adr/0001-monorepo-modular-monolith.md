# Monorepo with a .NET modular monolith and Aspire

> **Current state:** the web app is a normal Angular app; the PWA part (manifest, service worker) is not built yet.

The prototype was split across two repositories (`memeup-api`, `memup-web`). For a portfolio project, a Visitor should open one link and see the whole system, and one feature should land as one PR across API and UI. So we use a single repository: a .NET 10 modular monolith (API plus a separate Worker process for the Pipeline, sharing one solution) and an Angular PWA, orchestrated locally by .NET Aspire so that `git clone` → `aspire run` starts everything, with tracing included. Microservices were rejected because there is one developer, few users and no independent scaling need.

## Consequences

CI uses path filters so API and web build independently. Deployment still produces separate images (API, Worker, web via nginx).
