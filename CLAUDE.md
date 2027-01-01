# Courtside

Basketball hall manager: ASP.NET Core 10 API (`backend/`) and a React + strict TypeScript client (`frontend/`). The spec is in
`docs/system-spec`.

## Splitting development between subagents

Build every feature that touches both sides with two subagents in parallel:

1. The main session writes the API contract in `docs/api-contracts/`: route, parameters, JSON, status codes, rules, screen.
2. `backend-developer` builds only `backend/` and `frontend-developer` builds only `frontend/`, both from that contract.
3. The main session joins the two halves, runs all tests and tries the feature in a browser against the real API.
4. The read-only reviewers check the result: `code-reviewer`, `security-auditor`, `test-engineer`, `accessibility-reviewer`. Run
   the ones that fit the change.

Commit the two halves separately, so the history shows who built what. Merge the pull request with a merge commit, never a squash:
the docs link to these commits.

## Project rules

- Layers: `Core` has no dependencies, `Services` holds the business rules and never touches the database directly, `Data` holds EF Core
  and migrations, and controllers in `Api` stay thin.
- Hebrew is the source language. Wrap UI text in `t()` and add the English to `frontend/src/i18n/en.ts`; server messages go through
  `ServerText`. Hebrew mode shows only Hebrew and English mode only English.
- The AI only proposes. Nothing is saved until the user confirms the form.
- The demo logins are public: a demo account must never see or change real people's data (`docs/api-contracts/demo-privacy.md`).

## Keep the docs true

When behavior changes, update in the same pull request: the contract, `docs/system-spec`, `docs/framing.md` (status and what was learned),
the feature list and test counts in `README.md`, and `docs/subagent-development.md` for work done by the two developers.

## Checks

- `backend/`: `dotnet build Courtside.slnx -c Release`, `dotnet format Courtside.slnx --verify-no-changes`, `dotnet test`. The
  integration tests need PostgreSQL (`COURTSIDE_TEST_DB`).
- `frontend/`: `npm run typecheck`, `npm run lint`, `npm test`.
