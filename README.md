# 🏀 Courtside — Basketball Hall Manager

מערכת לניהול אולם כדורסל: השכרת מגרשים, ניהול קבוצות ושחקנים, יומן ו-RSVP, תקשורת עם שחקנים, ועוזר AI שמבין עברית חופשית.

A basketball hall management system: court rentals, team & player management, calendar with RSVP, player messaging, and a Hebrew natural-language AI booking assistant. Final project for an LLM course (HIT).

Built by **Eden Alon** · [eden-alon.com](https://eden-alon.com/) ([עברית](https://eden-alon.com/he/)) · [GitHub](https://github.com/EdenAlon23)

[![CI](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/ci.yml/badge.svg)](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/ci.yml)
[![CodeQL](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/codeql.yml/badge.svg)](https://github.com/EdenAlon23/courtside-hall-manager/actions/workflows/codeql.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-orange.svg)](LICENSE)

> **Status:** ✅ MVP complete (sprints S0–S5): bookings, teams and players, RSVP, messaging, Hebrew AI assistant, security scans.
>
> **Try it:** **https://courtside-hall-manager.vercel.app** → "כניסה לדמו" → one-click login as admin, coach or player ([demo accounts](#live-demo)).

<p align="center">
  <img src="docs/screenshots/ai-booking-flow.gif" width="300" alt="A coach types a Hebrew sentence, gets a priced proposal, confirms it in the booking form and sees the confirmation" />
</p>

| Hall manager's home | Calendar (desktop) |
|---|---|
| <img src="docs/screenshots/dashboard-admin-desktop.png" alt="Manager home: requests waiting, open debts, today's utilization and today's bookings per court" /> | <img src="docs/screenshots/calendar-desktop.png" alt="Hall calendar with all courts side by side" /> |

| Coach's home | Moving a booking | Phone calendar |
|---|---|---|
| <img src="docs/screenshots/dashboard-coach-mobile.png" width="260" alt="Coach home with the week's bookings, missing answers and the next practice" /> | <img src="docs/screenshots/move-booking-mobile.png" width="260" alt="Dialog that moves a booking to another court, date or time" /> | <img src="docs/screenshots/calendar-mobile.png" width="260" alt="Phone calendar with a strip of days and the bottom navigation" /> |

| AI booking proposal | AI message draft | Team roster | Player schedule + RSVP |
|---|---|---|---|
| <img src="docs/screenshots/ai-proposal-mobile.png" alt="AI proposal card with court, time and price" /> | <img src="docs/screenshots/ai-draft-mobile.png" alt="Message composer with an AI draft in the fields" /> | <img src="docs/screenshots/roster-mobile.png" alt="Roster with call and WhatsApp buttons" /> | <img src="docs/screenshots/player-schedule-mobile.png" alt="Player schedule with going/maybe/not going buttons" /> |

<sub>Screenshots and GIF are from the app running locally with the demo seed (Playwright, 390px phone and 1280px desktop).</sub>

### What works today

- **Personal home** (`/`): after signing in, everyone lands on what needs them now. The manager sees requests to approve, open debts, utilization and today's bookings per court; a coach sees the week's bookings, missing answers and the next practice; a player answers "going / maybe / not going" to the next event right there. Visitors see the landing page.
- **Anyone signed in can book**: press a free hour, or two hours for a range, and confirm the price. It works in the calendar and in a window that opens from any court on `/courts` and `/hall`; a "book a court" button goes straight to the first free hour. Visitors choose first and sign in after, without losing the choice. Players book for themselves only, up to 5 upcoming bookings.
- **Moving a booking**: change court, date, time, length or half without cancelling. The linked practice moves in the same transaction, and players are asked again if its start changed. Moving is no way around the cancellation window or the manager's approval, and an answer or approval given for the old time is refused with `409`.
- **A demo that never runs dry**: a background worker keeps the demo teams' bookings, practices and answers filled from 28 days back to 14 days ahead, so the live hall always looks in use. It never touches real teams or players (`Demo:RollingScheduleEnabled`).
- **Hall calendar** (`/calendar`, public): free/taken slots per court for any day, or a whole week of one court (`?view=week`); coaches and admins see their bookings labeled by team.
- **Bookings**: one-off or weekly series (with a dry-run preview of every date). Hours, 30-minute grid, minimum length and "not in the past" are enforced on the server. Prices are computed on the server with peak-hour rates.
- **No double bookings, even under a race**: a PostgreSQL `EXCLUDE USING gist` constraint rejects overlapping active bookings on the same court; the API turns it into `409 Conflict` with free alternatives (another court at the same time, or the nearest free time). An integration test fires 6 parallel requests for one slot and expects exactly one `201`.
- **Half-court bookings**: tap the court picture to rent the whole court or one half. Two teams can share a court at the same time, each on its own half at half price; the exclusion constraint also covers a "court units" range (`int4range`), so a full-court booking still blocks both halves.
- **Profile** (`/profile`): users edit their name and phone and change their password; a password change signs out every other session (all refresh tokens revoked, this browser gets new ones). The shared demo logins are read-only. The login page shows who is signed in and offers "switch account".
- **Team images**: coaches upload a logo or team photo. The browser shrinks it to 512px and re-encodes it (which drops EXIF/GPS metadata); the server accepts only PNG/JPEG/WebP recognized by their magic bytes, up to 1 MB, stores it in Postgres (`bytea`, own table) and serves it only to users who can see the team.
- **Hall map** (`/hall`): a live picture of every court and half: who is playing where right now (team color and logo, "until HH:MM"), refreshed every 30 seconds, with a slider to look at any time of the day. Bookings the viewer may not see appear only as "taken".
- **External links (no API keys)**: the admin sets the hall address in Hall settings, and players get Google Maps and Waze buttons. Every upcoming booking and team event has "add to Google Calendar", an `.ics` file for iPhone/Outlook (or the whole schedule at once), and a WhatsApp share with the time, court and a navigation link. The calendar shows Israeli holidays from the free [Hebcal](https://www.hebcal.com/home/developer-apis) API, fetched by the server and cached per month for 12 hours; if Hebcal is down the calendar simply shows no holiday badges.
- **Hebrew / English**: the "EN / עב" button in the header switches the whole UI and the page direction (RTL/LTR); the choice is remembered. Hebrew is the source language: UI text is wrapped in `t()` and `frontend/src/i18n/en.ts` holds the English, with a test that fails if any Hebrew string lacks a translation. The API answers validation messages in the same language (Accept-Language). Data people type (team, court and player names) and the AI booking assistant, which parses Hebrew sentences, stay as they are.
- **Cancellation policy**: cancelling less than 24 hours before the start is marked as a late cancellation and stays chargeable.
- **Payments** (admin): record cash/transfer/Bit/card payments per booking, with an outstanding-balance report.
- **Utilization report** (`/admin/utilization`, admin): how full the hall is by court, weekday and hour, for the last 7 or 30 days or the next 7, with a heatmap. A half-court booking counts as half.
- **User administration** (`/admin/users`, admin): search accounts, change a role, block or unblock sign-in, and connect a player's account to their roster card, so they see the team's schedule and messages. Every change is in the audit log.
- **Teams and rosters** (`/teams`): coaches manage their own teams; each player has a phone stored in E.164 (`+9725...`), optional guardian details and an explicit SMS/WhatsApp consent flag. Tap-to-call (`tel:`) and WhatsApp (`wa.me`) links on every player. One player can be on several teams. Another coach gets `404` on a roster that is not theirs. A whole team can be **imported from a CSV file**: every row is checked before anything is saved, and imported players start without messaging consent.
- **Game stats and NBA twins** (`/stats`): coaches record each game's box score (minutes, points, rebounds, assists, steals, blocks, turnovers and made/attempted shots; points follow the shots, and made can never exceed attempted, checked in the form, the API and by database constraints). The players table shows everyone's averages next to the **most similar NBA player**, and each team next to its most similar NBA team, with photos, logos and a similarity score. NBA season averages and live scores come from ESPN's public JSON (no key), fetched by the server and cached (6 hours for stats, 30 seconds for scores); photos and logos are served through the API so the site's strict CSP/COEP stay same-origin. Matching: players are compared per 36 minutes, teams on pace-free ratios, every feature as a z-score against the NBA distribution, similarity = 100·exp(-d²/2) of the weighted RMS distance. If ESPN is down, the table still shows our averages.
- **Team events and RSVP**: booking a court for a team can create a linked practice (cancelled together with the booking); coaches add games and other events. Players answer "going / maybe / not going" from `/schedule`; coaches see counts, who has not answered, and can send a reminder to just those players. The team page also reports, per player, how often they said yes, no or nothing over a period.
- **Messaging with a delivery report**: a message fans out to one row per player and channel (in-app, SMS, WhatsApp, e-mail) in a transactional outbox. A background worker sends them with retries and exponential backoff. Players without consent are recorded as *Skipped* for SMS/WhatsApp, never sent. In the demo, SMS/WhatsApp/e-mail use a **simulated provider** (real statuses, no real messages); in-app messages land in the player's `/inbox` with read receipts.
- **AI booking assistant** (`/calendar`, coaches and admins): write "מגרש 2 ביום שלישי ב-20:00 לשעתיים להפועל נוער" and get a checked proposal: court, team, time, **server-computed price**, availability and free alternatives, or a follow-up question ("באיזה מגרש?") when something is missing. The assistant never writes to the database: "המשך לאישור" opens the normal booking form prefilled, and only that form creates the booking (BR-08). Hall rules (opening hours, 30-minute grid, not in the past) are re-checked on the server, so a wrong guess shows up as a clear issue, not a bad booking.
- **AI message drafts**: "נסח עם AI" in the team message composer turns a one-line intent into a friendly or formal Hebrew message, placed in the normal fields for the coach to edit before sending. Messages written this way are stored as AI-assisted.
- **AI guardrails**: daily quota per user (30, logged in `AiUsageLogs` with token counts), 15-second timeout, strict tool schema (court and team ids are enums of the real ids, so the model cannot invent one), and every value is validated again on the server. If the model is unavailable (503) or the quota is used up (429), the UI says so and the normal form keeps working.

- **"Night court" design**: dark theme with basketball orange, Rubik display headings over Heebo, half-court lines drawn behind every page, and small motion: a bouncing-ball loader, cards that rise in, and a "swish" when a booking is confirmed. The theme remaps the Tailwind palette in one place (`frontend/src/index.css`), so components keep semantic classes. All motion is off under `prefers-reduced-motion`, and every animated element is decorative (`aria-hidden`), with the text in a live region.

### AI providers and evaluation

| Provider | When | Notes |
|---|---|---|
| Claude (`claude-haiku-5-5`, tool use + structured output) | `Ai__AnthropicApiKey` is set on the API | Small, cheap model: the task is extraction, not reasoning. |
| Rule-based Hebrew parser | No key (local dev, CI) | Deterministic regex parser for dates, times, durations, court and team names. |

`backend/tests/Courtside.Services.Tests/Ai/booking-eval-he.json` holds 30 Hebrew booking sentences with the expected fields (relative dates, "שעה וחצי", "בשמונה בערב", missing court, ...). Run it with `dotnet run --project backend/tools/Courtside.AiEval -- rules` or, with a key in `Ai__AnthropicApiKey`, against Claude. The live Claude run is also a manual GitHub Actions workflow, [AI eval (Claude)](.github/workflows/ai-eval.yml), which prints the per-sentence results in the job summary. **Result against Claude (`claude-haiku-5-5`, 2026-12-16): 30/30 fully correct** (target: 24/30), about 42K input and 10K output tokens for the whole set, roughly one US cent. See the [workflow run](https://github.com/EdenAlon23/courtside-hall-manager/actions/runs/49743342127) for each sentence. A [repeat on 2026-12-31](https://github.com/EdenAlon23/courtside-hall-manager/actions/runs/52927848110) scored 29/30: the model left the hour empty for "מחר בצהריים" (tomorrow at noon), and the app asks for the hour in that case. The rule-based fallback also scores 30/30, but it was written against these same sentences, so that number only shows the plumbing works; the Claude score is the meaningful one.

## Quality and security

| Check | Result |
|---|---|
| Tests | Backend: 244 unit + 347 integration (real PostgreSQL); frontend: 398 (Vitest + Testing Library). All in CI on every PR. |
| Lighthouse (mobile, production build) | Performance 91–99 · Accessibility 100 · Best Practices 100 · SEO 100 (home, calendar day and week, hall map, login; 2026-12-30) |
| CodeQL (C#, TypeScript, Actions) | Every push/PR + weekly |
| Trivy | API container image on every backend change + weekly; fails on Critical, all findings go to the Security tab |
| OWASP ZAP baseline | Passive DAST of the live demo, weekly + on demand; findings are filed as a GitHub issue |
| QA edge-case audit | Weekly run of [tools/qa](tools/qa) (~300 API probes and 552 page loads) on a local stack; reports in [docs/qa](docs/qa), each fixed finding gets an xUnit gate |
| Dependabot, dependency review, secret scanning | Weekly updates, PRs blocked on High-severity dependencies |

Security design (JWT with rotating HttpOnly `SameSite=Strict` refresh cookie, Argon2id, strict CSP and headers, rate limiting, server-side validation, IDOR checks returning 404, Postgres exclusion constraint against double booking) is described in [spec §5](docs/system-spec/03-design-level-spec.md). Report vulnerabilities via [SECURITY.md](SECURITY.md).

## System specification

Start with the one-page [project framing](docs/framing.md): the problem, a testable definition of done and what is out of scope.

All design documents are in [`docs/system-spec`](docs/system-spec/README.md):

| # | Document |
|---|---|
| 01 | [Business plan](docs/system-spec/01-business-plan.md) |
| 02 | [Business spec & kickoff](docs/system-spec/02-business-spec-and-kickoff.md) |
| 03 | [Design-level spec: architecture, DB, API, security](docs/system-spec/03-design-level-spec.md) |
| 04 | [PRD](docs/system-spec/04-prd.md) |
| 05 | [MVP preparation](docs/system-spec/05-mvp-prep.md) |

## Stack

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

## Claude Code subagents

A **subagent** is a separate Claude instance that a Claude Code session starts for one focused task. It gets its own context window, instructions and tools, and returns only a report. Courtside defines six in [`.claude/agents`](.claude/agents), and all six have really run: two write the code and four review it.

### Development: one agent for the backend, one for the frontend

A feature that touches both sides is split between two subagents that work **in parallel**:

| Subagent | Builds | Never touches |
|---|---|---|
| [`backend-developer`](.claude/agents/backend-developer.md) | `backend/`: the API, business rules, queries and their tests | `frontend/`, the contract |
| [`frontend-developer`](.claude/agents/frontend-developer.md) | `frontend/`: the screens, API calls, English texts and their tests | `backend/`, the contract |

The main session first writes an **API contract** ([`docs/api-contracts`](docs/api-contracts)), so the frontend can be built before the API exists. Afterwards it joins the halves, runs all tests and tries the feature in a browser. [`CLAUDE.md`](CLAUDE.md) makes this the rule for every such feature.

Nine features were built this way: five on 2026-12-22, two on 2026-12-30 and two on 2027-01-01. The code before them was not.

| Feature | Contract | Backend commit | Frontend commit |
|---|---|---|---|
| Utilization report by court, weekday and hour | [contract](docs/api-contracts/utilization-report.md) | [`5a4021b`](https://github.com/EdenAlon23/courtside-hall-manager/commit/5a4021b4e293f4cf767678afee547b52db6069bc) | [`5b0d386`](https://github.com/EdenAlon23/courtside-hall-manager/commit/5b0d386d5a32e35e808d29f35296939ac0a06f43) |
| Roster import from CSV | [contract](docs/api-contracts/roster-import.md) | [`1a3dcfd`](https://github.com/EdenAlon23/courtside-hall-manager/commit/1a3dcfd63da1074197680484a29990efee2f6466) | [`efaa75c`](https://github.com/EdenAlon23/courtside-hall-manager/commit/efaa75c184c0a3aeb7b56113a8a45d8c0cd11d7b) |
| RSVP report for a team | [contract](docs/api-contracts/attendance-report.md) | [`ffcb6ce`](https://github.com/EdenAlon23/courtside-hall-manager/commit/ffcb6cef51721bbfc594c3be94416e7ce9a1e8c2) | [`4ccd992`](https://github.com/EdenAlon23/courtside-hall-manager/commit/4ccd9929cefe1761f58af8402bc4565a1dcb97a7) |
| Week view of the calendar, and user administration | [week](docs/api-contracts/week-availability.md), [users](docs/api-contracts/user-administration.md) | [`d12cd9b`](https://github.com/EdenAlon23/courtside-hall-manager/commit/d12cd9b73dd029c96def94abf526bc79fcd035cd) | [`18f3cb6`](https://github.com/EdenAlon23/courtside-hall-manager/commit/18f3cb650c6a5efa2bcdd62751b4c0d71e86d54a) |
| Personal home, and moving a booking | [home](docs/api-contracts/home-summary.md), [move](docs/api-contracts/move-booking.md) | [`d105295`](https://github.com/EdenAlon23/courtside-hall-manager/commit/d10529569418f1084483e9b36f9e9b10f1d3f638) | [`1ad5bfb`](https://github.com/EdenAlon23/courtside-hall-manager/commit/1ad5bfb928f1738beb645425dc3c5acdc129a939) |
| Players book a court: an hour, a range, or from a court | [contract](docs/api-contracts/player-booking.md) | [`cc950a9`](https://github.com/EdenAlon23/courtside-hall-manager/commit/cc950a9942ae358f1bb6bed4bd7991b2ea59772c) | [`726c4ee`](https://github.com/EdenAlon23/courtside-hall-manager/commit/726c4eeea3997178366682c834790e865c15351f) |
| Demo accounts never see real people's details | [contract](docs/api-contracts/demo-privacy.md) | [`13b2b6a`](https://github.com/EdenAlon23/courtside-hall-manager/commit/13b2b6a359ccc03c55c7a5d1cbfb5c959c29300a) | [`3e132be`](https://github.com/EdenAlon23/courtside-hall-manager/commit/3e132befcb3d00378c37d85e21a5df25ee595532) |

Who built what, what the reviews found and what did not work the first time is in the [development log](docs/subagent-development.md) (Hebrew).

![Utilization report](docs/screenshots/utilization-desktop.png)

![Week view: one court, every hour of the week](docs/screenshots/week-view-desktop.png)

### Review: four read-only agents

A reviewer that did not write the code judges it more critically. These four can only read (`Read`, `Grep`, `Glob`): they report, and the main session checks each finding before anything is changed.

| Subagent | What it checks in Courtside | Findings: whole codebase | Findings: first three features | Findings: next two features | Findings: home and moving | Findings: player booking |
|---|---|---|---|---|---|---|
| [`code-reviewer`](.claude/agents/code-reviewer.md) | Clean Architecture layers, booking rules, races, queries, React Query caches | 6 | 2 | 4 | 5 | 5 |
| [`security-auditor`](.claude/agents/security-auditor.md) | Access to other teams' data, sessions, input, AI limits, privacy, CI workflows | 1 | 3 | 1 | 6 | 5 |
| [`test-engineer`](.claude/agents/test-engineer.md) | Business rules that no test would catch if they broke | 5 | 7 | 5 | 8 | 6 |
| [`accessibility-reviewer`](.claude/agents/accessibility-reviewer.md) | WCAG 2.2 AA, keyboard, screen readers, Hebrew and English direction | 5 | 3 | 5 | 8 | 8 |

Of these 98 findings, 90 led to a change. The demo privacy work had a security review only: 6 findings, all fixed. The most important: 12 parallel requests all passed an AI quota of 2, because the count was checked before the usage was saved. A new test reproduced it before the fix. The full lists, including what was not fixed and why, are in the [first review](docs/qa/2026-12-22-subagent-review.md) and the [development log](docs/subagent-development.md).

**Run them again:** open the repository in Claude Code and ask, for example, "Build the password reset with the backend-developer and frontend-developer subagents". Claude Code loads the definitions when the session starts.

Besides these six, Claude Code's built-in `web-fetch` subagent ran once, during the [QA audit](docs/qa/2026-12-19-edge-case-audit.md). Subagents are development tools and not part of the application: the booking assistant and message drafts call the Claude API from the backend (see [AI providers and evaluation](#ai-providers-and-evaluation)).

## Repository layout

```
backend/    ASP.NET Core 10 — Courtside.Core · .Data · .Services · .Api (+ tests)
frontend/   React + TypeScript (Vite) — components · pages · services · hooks · models · utils
docs/       System specification, API contracts, QA and privacy documents
.claude/    Claude Code subagents (two developers, four reviewers)
CLAUDE.md   Instructions for Claude Code: how work is split between subagents
.github/    CI, CodeQL, Trivy, ZAP baseline, Dependency Review, Dependabot, AI evaluation, live smoke test, encrypted DB backup, uptime check
docs/screenshots/  README images (generated with Playwright)
```

## Live demo

**🌐 https://courtside-hall-manager.vercel.app** · API docs: [`/swagger`](https://courtside-hall-manager.vercel.app/swagger)

The free API host sleeps when idle, so the first request can take up to a minute.

| Role | E-mail | Password |
|---|---|---|
| Hall admin | `admin@courtside.demo` | `Demo!Admin2026` |
| Coach | `coach@courtside.demo` | `Demo!Coach2026` |
| Player | `player@courtside.demo` | `Demo!Player2026` |

The login page also has one-click demo buttons. These accounts are public on purpose, and the demo teams are fictional. Real people's teams, contact details and names on bookings are hidden from them ([contract](docs/api-contracts/demo-privacy.md)). Because anyone can use them, the demo admin can view but not change users, courts or hall settings, the demo logins can't be locked out, deactivated or demoted, and their profiles are read-only (see the [QA audit](docs/qa/2026-12-19-edge-case-audit.md)).

## License

[MIT](LICENSE)
