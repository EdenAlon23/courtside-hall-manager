# 🏀 Courtside — Basketball Hall Manager

מערכת לניהול אולם כדורסל: השכרת מגרשים, ניהול קבוצות ושחקנים, יומן ו-RSVP, תקשורת עם שחקנים, ועוזר AI שמבין עברית חופשית.

A basketball hall management system: court rentals, team & player management, calendar with RSVP, player messaging, and a Hebrew natural-language AI booking assistant. Final project for an LLM course (HIT).

> **Status:** 📐 Specification phase. Development has not started yet.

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
| Database | PostgreSQL (Supabase), EF Core Code-First migrations |
| Frontend | React + TypeScript (strict) + Vite, Tailwind, mobile-first, Hebrew RTL |
| Auth | JWT access token + rotating refresh token (HttpOnly cookie), Argon2id |
| AI | Claude API (tool use) for natural-language booking and message drafting |
| Hosting | Vercel (frontend) + Render (API, Docker) |
| Security | CodeQL, Dependabot, secret scanning, dependency review, Trivy, OWASP ZAP |

## Live demo

Coming with the MVP. The demo link and the demo accounts (Admin / Coach / Player) will be listed here.

## License

[MIT](LICENSE)
