# QA edge-case audit

Three scripts that re-run the edge-case audit from [docs/qa](../../docs/qa). They write data, so run them only against a
**local** stack (API + Postgres + Vite), never against the live site.

| Script | What it checks |
| --- | --- |
| `edge-case-audit.mjs` | ~280 API probes: auth (lockout, JWT tampering, refresh rotation, deactivation), the read-only demo admin, IDOR across 19 endpoints, booking rules and races, half courts, payments, players/games/images, messages, AI, settings, user administration, roster import, reports, week view, audit log, privacy rights, extreme input (NUL characters, year 9999, huge page numbers, UTC offsets), the home page, moving bookings, players' own bookings and what the demo admin may see of them, double submits, answers to events, Hebrew error messages, the last hall admin, generic HTTP. |
| `ui-sweep.cjs` | Every page × 3 demo roles × Hebrew/English × 4 screen sizes, phone to desktop, plus the admin-only screens as a real admin when `QA_DB_URL` is set (~550 page loads, all languages and roles in parallel, ~3 minutes): blank or stuck pages, horizontal overflow, console errors, `dir`/`lang`, Hebrew text in English mode. |
| `ui-dialogs.cjs` | Every dialog a coach can open by button, Hebrew/English, on a 360×640 phone held both ways (~80 checks, ~1.5 minutes): off-screen or sideways-scrolling dialogs, focus, Escape, Hebrew text in English mode. |

Every finding that gets fixed also gets an xUnit gate in
`backend/tests/Courtside.Api.IntegrationTests/QaAuditRegressionTests.cs`, so CI keeps it fixed between audits.

## Run

```bash
# 1. Postgres with the dev database (docker compose up db, or a local server)
# 2. API with the rate limits lifted, so probes measure behavior and not throttling
cd backend/src/Courtside.Api
RateLimiting__AuthPermitPerMinute=100000 RateLimiting__GlobalPermitPerMinute=100000 \
RateLimiting__EdgePermitPerMinute=100000 RateLimiting__EdgeAuthPermitPerMinute=100000 \
dotnet run --launch-profile http          # http://localhost:5230
# 3. Web app
cd frontend && npm run dev                # http://localhost:5173
# 4. Audit (needs psql on PATH: the script promotes one fresh account to a real admin, since the demo admin is read-only)
QA_API=http://localhost:5230/api/v1 QA_DB_URL=postgresql://courtside:courtside_dev@localhost:5432/courtside \
  node tools/qa/edge-case-audit.mjs qa-api-results.json
QA_WEB=http://localhost:5173 QA_DB_URL=postgresql://courtside:courtside_dev@localhost:5432/courtside \
  node tools/qa/ui-sweep.cjs qa-ui-findings.txt
QA_WEB=http://localhost:5173 node tools/qa/ui-dialogs.cjs
```

All exit with code 1 when something fails. Save each run's report as `docs/qa/YYYY-MM-DD-edge-case-audit.md`.
