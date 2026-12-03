# Iterations

Full plan: `SPEC.md` section 13. Mark tasks done only when they meet the definition of done in `CLAUDE.md`.

## Current: I0 Walking skeleton

Exit check: the empty app is live at a public URL and CI is green.

- [x] Repository with `SPEC.md`, `CLAUDE.md`, `docs/agent-log.md`, `.gitignore`, `.editorconfig`
- [x] .NET solution with Domain, Application, Infrastructure, Api projects and the three test projects
- [x] Architecture tests: layer references; no `DbContext` in controllers; no `IgnoreQueryFilters` outside `PlatformQuery`; no system clock in Domain
- [x] `GET /api/health` returning version and database status
- [x] Vue 3 + Vite + TypeScript app with Naive UI, router, Pinia, vue-i18n, layout with sidebar, light and dark theme
- [ ] Mock mode with MSW (`npm run dev:mock`) and a "Mock data" badge
- [ ] Home page that calls `/api/health`
- [ ] Nginx image: static files, SPA fallback, `/api` and `/api/hubs` proxy, security headers
- [ ] Docker Compose: postgres, api, nginx
- [ ] GitHub Actions on pull requests: lint, type check, unit and architecture tests, build both images
- [ ] GitHub Actions on main: push images to ghcr.io, deploy to Azure Container Apps (OIDC), Neon connection from secrets
- [ ] README: what this is, how to run it, live URL

## Next: I1 Sign-in, roles and tenant isolation

See `SPEC.md` section 13.
