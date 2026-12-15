# 🏀 Courtside — Basketball Hall Manager

מערכת לניהול אולם כדורסל: השכרת מגרשים, ניהול קבוצות ושחקנים, יומן ו-RSVP, תקשורת עם שחקנים, ועוזר AI שמבין עברית חופשית.

A basketball hall management system: court rentals, team & player management, calendar with RSVP, player messaging, and a Hebrew natural-language AI booking assistant. Final project for an LLM course (HIT).

[![CI](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/ci.yml/badge.svg)](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/ci.yml)
[![CodeQL](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/codeql.yml/badge.svg)](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/codeql.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-orange.svg)](LICENSE)

> **Status:** 📅 Sprint S2 — hall calendar, one-off and weekly bookings, conflict prevention, payments. Teams, players and messaging arrive in S3.

### What works today

- **Hall calendar** (`/calendar`, public): free/taken slots per court for any day; coaches and admins see their bookings labeled by team.
- **Bookings**: one-off or weekly series (with a dry-run preview of every date). Hours, 30-minute grid, minimum length and "not in the past" are enforced on the server. Prices are computed on the server with peak-hour rates.
- **No double bookings, even under a race**: a PostgreSQL `EXCLUDE USING gist` constraint rejects overlapping active bookings on the same court; the API turns it into `409 Conflict` with free alternatives (another court at the same time, or the nearest free time). An integration test fires 6 parallel requests for one slot and expects exactly one `201`.
- **Cancellation policy**: cancelling less than 24 hours before the start is marked as a late cancellation and stays chargeable.
- **Payments** (admin): record cash/transfer/Bit/card payments per booking, with an outstanding-balance report.
- **Teams and rosters** (`/teams`): coaches manage their own teams; each player has a phone stored in E.164 (`+9725...`), optional guardian details and an explicit SMS/WhatsApp consent flag. Tap-to-call (`tel:`) and WhatsApp (`wa.me`) links on every player. One player can be on several teams. Another coach gets `404` on a roster that is not theirs.
- **Team events and RSVP**: booking a court for a team can create a linked practice (cancelled together with the booking); coaches add games and other events. Players answer "going / maybe / not going" from `/schedule`; coaches see counts, who has not answered, and can send a reminder to just those players.
- **Messaging with a delivery report**: a message fans out to one row per player and channel (in-app, SMS, WhatsApp, e-mail) in a transactional outbox. A background worker sends them with retries and exponential backoff. Players without consent are recorded as *Skipped* for SMS/WhatsApp, never sent. In the demo, SMS/WhatsApp/e-mail use a **simulated provider** (real statuses, no real messages); in-app messages land in the player's `/inbox` with read receipts.
- **AI booking assistant** (`/calendar`, coaches and admins): write "מגרש 2 ביום שלישי ב-20:00 לשעתיים להפועל נוער" and get a checked proposal: court, team, time, **server-computed price**, availability and free alternatives, or a follow-up question ("באיזה מגרש?") when something is missing. The assistant never writes to the database: "המשך לאישור" opens the normal booking form prefilled, and only that form creates the booking (BR-08). Hall rules (opening hours, 30-minute grid, not in the past) are re-checked on the server, so a wrong guess shows up as a clear issue, not a bad booking.
- **AI message drafts**: "נסח עם AI" in the team message composer turns a one-line intent into a friendly or formal Hebrew message, placed in the normal fields for the coach to edit before sending. Messages written this way are stored as AI-assisted.
- **AI guardrails**: daily quota per user (30, logged in `AiUsageLogs` with token counts), 15-second timeout, strict tool schema (court and team ids are enums of the real ids, so the model cannot invent one), and every value is validated again on the server. If the model is unavailable (503) or the quota is used up (429), the UI says so and the normal form keeps working.

- **"Night court" design**: dark theme with basketball orange, Rubik display headings over Heebo, half-court lines drawn behind every page, and small motion: a bouncing-ball loader, cards that rise in, and a "swish" when a booking is confirmed. The theme remaps the Tailwind palette in one place (`frontend/src/index.css`), so components keep semantic classes. All motion is off under `prefers-reduced-motion`, and every animated element is decorative (`aria-hidden`), with the text in a live region.

### AI providers and evaluation

| Provider | When | Notes |
|---|---|---|
| Claude (`claude-haiku-5-5`, tool use + structured output) | `Ai__AnthropicApiKey` is set on the API | Small, cheap model: the task is extraction, not reasoning. |
| Rule-based Hebrew parser | No key (local dev, CI, demo until the key is added) | Deterministic regex parser for dates, times, durations, court and team names. |

`backend/tests/Courtside.Services.Tests/Ai/booking-eval-he.json` holds 30 Hebrew booking sentences with the expected fields (relative dates, "שעה וחצי", "בשמונה בערב", missing court, ...). Run it with `dotnet run --project backend/tools/Courtside.AiEval -- rules` or, with a key in `Ai__AnthropicApiKey`, against Claude. **Honest caveat:** the rule-based parser scores 30/30, but it was written against these same sentences, so that number only shows the plumbing works; the meaningful score is the Claude run, which needs the key.

## System specification

All design documents are in [`docs/system-spec`](docs/system-spec/README.md):

| # | Document |
|---|---|
| 01 | [Business plan](docs/system-spec/01-business-plan.md) |
| 02 | [Business spec & kickoff](docs/system-spec/02-business-spec-and-kickoff.md) |
| 03 | [Design-level spec: architecture, DB, API, security](docs/system-spec/03-design-level-spec.md) |
| 04 | [PRD](docs/system-spec/04-prd.md) |
| 05 | [MVP preparation](docs/system-spec/05-mvp-prep.md) |

## Planned stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 10 Web API, Clean Architecture (Core / Data / Services / Api) |
| Database | PostgreSQL (Neon), EF Core Code-First migrations |
| Frontend | React + TypeScript (strict) + Vite, Tailwind, mobile-first, Hebrew RTL |
| Auth | JWT access token + rotating refresh token (HttpOnly cookie), Argon2id |
| AI | Claude API (tool use) for natural-language booking and message drafting |
| Hosting | Vercel (frontend) + Render (API, Docker) |
| Security | CodeQL, Dependabot, secret scanning, dependency review, Trivy, OWASP ZAP |

## Run locally

**Option A — Docker (one command):**

```bash
docker compose up --build
# Web: http://localhost:5173   API: http://localhost:5230/swagger
```

**Option B — without Docker** (needs .NET 10 SDK, Node 22, and a local PostgreSQL matching `backend/src/Courtside.Api/appsettings.Development.json`):

```bash
cd backend && dotnet run --project src/Courtside.Api     # http://localhost:5230
cd frontend && npm install && npm run dev                 # http://localhost:5173
```

## Repository layout

```
backend/    ASP.NET Core 10 — Courtside.Core · .Data · .Services · .Api (+ tests)
frontend/   React + TypeScript (Vite) — components · pages · services · hooks · models · utils
docs/       System specification
.github/    CI, CodeQL, Dependency Review, Dependabot, keep-alive
```

## Live demo

**🌐 https://courtside-hall-manager.vercel.app** · API docs: [`/swagger`](https://courtside-hall-manager.vercel.app/swagger)

The free API host sleeps when idle, so the first request can take up to a minute.

| Role | E-mail | Password |
|---|---|---|
| Hall admin | `admin@courtside.demo` | `Demo!Admin2026` |
| Coach | `coach@courtside.demo` | `Demo!Coach2026` |
| Player | `player@courtside.demo` | `Demo!Player2026` |

The login page also has one-click demo buttons. These accounts are public on purpose and hold fictional data only.

## License

[MIT](LICENSE)
