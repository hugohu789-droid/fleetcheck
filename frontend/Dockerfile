# Front-end image (SPEC 11.1): builds the Vue app, then serves it with Nginx, which also forwards
# /api and /api/hubs to the back end so the browser sees a single origin.

# ---- build ----
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# Type check, then a normal (non-mock) build. It has MSW and its worker only while the live mock list
# (src/mocks/live/list.ts) has entries, answering just those (SPEC 6.3).
# The product's name and contact address, when they differ from src/shared/brandDefaults.ts:
# docker build --build-arg VITE_BRAND_NAME="New Name" frontend
ARG VITE_BRAND_NAME=""
ARG VITE_CONTACT_EMAIL=""
RUN npm run build

# ---- runtime ----
# Unprivileged variant of the official NGINX image: runs as a non-root user and listens on 8080.
FROM nginxinc/nginx-unprivileged:1.30-alpine
# Files in templates/ are run through envsubst at start-up into conf.d/, so the back-end address
# (API_UPSTREAM, e.g. http://api:8080) is set per environment without rebuilding the image.
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY nginx/security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY --from=build /app/dist /usr/share/nginx/html
ENV API_UPSTREAM=http://api:8080
# Address range whose X-Forwarded-For / X-Forwarded-Proto this server trusts (nginx/default.conf.template).
# By default no one: 192.0.2.1 is a documentation address (RFC 5737), never a real peer. Azure sets it
# to 0.0.0.0/0 (infra/main.bicep).
ENV TRUSTED_PROXY=192.0.2.1/32
# The largest upload of a receipt or photo, with its form (nginx/default.conf.template). Azure sets a lower one (infra/main.bicep).
ENV UPLOAD_LIMIT=11m
EXPOSE 8080
