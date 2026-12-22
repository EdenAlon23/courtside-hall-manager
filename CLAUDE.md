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

Commit the two halves separately, so the history shows who built what.

## Checks

- `backend/`: `dotnet build Courtside.slnx -c Release`, `dotnet format Courtside.slnx --verify-no-changes`, `dotnet test`. The
  integration tests need PostgreSQL (`COURTSIDE_TEST_DB`).
- `frontend/`: `npm run typecheck`, `npm run lint`, `npm test`.
