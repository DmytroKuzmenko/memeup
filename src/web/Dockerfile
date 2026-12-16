# Docker Hub images; CI passes REGISTRY=mirror.gcr.io to avoid Docker Hub's anonymous pull limit.
ARG REGISTRY=docker.io
FROM ${REGISTRY}/library/node:24-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci --ignore-scripts
COPY . .
RUN npm run build

# Unprivileged nginx (port 8080) serving the static app. /api and /media are routed to the API by Traefik.
FROM ${REGISTRY}/nginxinc/nginx-unprivileged:1.28-alpine-slim
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY nginx-security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY --from=build /web/dist/web/browser /usr/share/nginx/html
EXPOSE 8080
