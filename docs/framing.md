# Project framing

The problem, what "done" means and what is left out, on one page. Written on 2026-12-22 from the [system specification](system-spec/README.md) of 2026-12-04 and updated with what changed since. The specification (Hebrew) holds the details.

## Problem

Small and mid-size basketball halls run on phone calls, WhatsApp groups and spreadsheets.

- **The hall manager** gets double bookings, cannot see which hours stay empty, and chases payments by hand.
- **The coach** looks for a free court and asks 12–15 players one by one who is coming.
- **The player** misses time changes that get lost in a busy group chat.

**Goal:** one hall manages its courts, teams and players in one place, with no double bookings and no manual coordination. A coach can book by writing an ordinary Hebrew sentence.

These pains come from our own description of the domain, not from interviews or market research.

## Definition of done

Each line can be checked by someone who did not build the project. Status is from 2027-01-01.

| # | Done when | How to check | Status |
|---|---|---|---|
| 1 | Two active bookings can never overlap on the same part of a court, even in parallel | `ConcurrentRequestsForTheSameSlot_ExactlyOneSucceeds_OthersGet409` and `ExclusionConstraint_RejectsOverlapWrittenDirectlyToTheDatabase` | ✅ |
| 2 | The AI assistant understands at least 24 of 30 Hebrew booking sentences | Live runs of `ai-eval.yml`: [2026-12-16](https://github.com/EdenAlon23/courtside-hall-manager/actions/runs/49743342127), [2026-12-31](https://github.com/EdenAlon23/courtside-hall-manager/actions/runs/52927848110) | ✅ 30/30, then 29/30: Claude left the hour empty for "מחר בצהריים" (tomorrow at noon) |
| 3 | The AI never saves a booking by itself | `POST /ai/booking/parse` returns a proposal; only `POST /bookings`, sent by the user's form, writes | ✅ |
| 4 | A coach cannot reach another coach's team | `OtherCoach…` integration tests expect 403 or 404 | ✅ |
| 5 | A message to a team gives a delivery status per player, and SMS/WhatsApp is never sent without consent | `TeamMessage_SkipsWithoutConsent_DeliversThroughOutbox_AndReachesPlayerInbox` | ✅ with a simulated SMS/WhatsApp provider |
| 6 | Every **Must** story in the [PRD](system-spec/04-prd.md) works on a phone and a desktop | The 5-minute [demo scenario](system-spec/05-mvp-prep.md), then the PRD line by line | ✅ The last two, the week view (B2, D1) and the user roles screen (A2), were added on 2026-12-22 |
| 7 | Test coverage of the services layer is at least 70% | `dotnet test --collect "XPlat Code Coverage"` | ✅ 82.2% of lines on 2027-01-01 |
| 8 | Lighthouse mobile scores above 90 | Lighthouse on a production build | ✅ 91–100 on 2026-12-30 |
| 9 | `main` is ready to merge into: build, format, lint, types and all tests pass | [CI](../.github/workflows/ci.yml) on every pull request | ✅ Since 2027-01-01 a branch rule blocks a merge until the backend and frontend jobs pass |
| 10 | No open High or Critical security finding | Security tab (CodeQL, Trivy, Dependabot) | ✅ none open on 2027-01-01. The repository owner checked the code scanning tab by hand |
| 11 | The live demo runs the code on `main` | [courtside-hall-manager.vercel.app](https://courtside-hall-manager.vercel.app) | ✅ since 2026-12-23. The site and the API deploy on every merge; [`live-smoke.yml`](../.github/workflows/live-smoke.yml) signs in, books and cancels on the live site |
| 12 | A coach books a court in under 30 seconds | Timed run with a person who does not know the app | ⚠️ borderline: about 30 seconds on 2027-01-01, as reported by the repository owner, not to the second. That is at the target, not clearly under it |

## Out of scope

- Online card payments. The admin records payments by hand.
- More than one hall in the same installation.
- A native mobile app. The site is built for phones first.
- Leagues and standings.
- Real SMS, WhatsApp and e-mail delivery. It costs money and needs business verification, so a simulated provider stands in behind `INotificationSender`.
- Two-way chat, and sign-in with Google.

**Planned as "Should" and not built as planned:**

- Password reset by e-mail (A3), because no real e-mail is sent.
- Connecting a new account to a player card automatically by phone number (A4). The app does not verify phones or e-mails, so the admin does it by hand at `/admin/users` ([contract](api-contracts/user-administration.md)).

**Added after the first specification:** half-court bookings, team images, the live hall map, English, calendar export, game statistics, the privacy tools, a personal home page, moving a booking and court booking by players. Calendar sync and game results were out of scope at first.

## How the specification changed while building

The commits are the evidence. Each turn went from the specification to code and to a check, and what we learned went back into the specification.

| Turn | Built | What we learned | What changed in the specification |
|---|---|---|---|
| 1 | Bookings ([`05a7812`](https://github.com/EdenAlon23/courtside-hall-manager/commit/05a781235d0125b56db3720fd91d16b1cdf83990)) | A booking belongs to a team, so teams were needed one sprint earlier than planned | The teams table moved from sprint 3 to sprint 2, and the exact behavior of a conflict was written down: a 409 with alternatives |
| 2 | AI assistant ([`eaa1b63`](https://github.com/EdenAlon23/courtside-hall-manager/commit/eaa1b63d488e7506a690b2e6454194e604ac9e47)) | The first live call failed: the Claude API rejected the tool schema ([`4b05a7b`](https://github.com/EdenAlon23/courtside-hall-manager/commit/4b05a7b0ad8eed5db8704a715bbc6958571a0f26)) | New schema, and a live evaluation whose score is recorded ([`3c069a9`](https://github.com/EdenAlon23/courtside-hall-manager/commit/3c069a975a9eeee1f1d85946ecc01b5caaa4289f)) |
| 3 | Half-court bookings ([`b9a5bfd`](https://github.com/EdenAlon23/courtside-hall-manager/commit/b9a5bfd37efade285dea411359d3b45b4c9fbe72)) | The owner asked to rent out half a court, which "one booking per court" did not allow | The constraint compares court halves as well as time |
| 4 | Security scans ([`3c2309a`](https://github.com/EdenAlon23/courtside-hall-manager/commit/3c2309afaba99d91dbb20ea82cdcf7196c1e1199)) | The scan of the live site found nothing High or Medium, but headers that could be stricter | A stricter content policy ([`d769cb9`](https://github.com/EdenAlon23/courtside-hall-manager/commit/d769cb9f19f9013c04777176ac55f606222c0fb8)) |
| 5 | Week view and user administration ([`d12cd9b`](https://github.com/EdenAlon23/courtside-hall-manager/commit/d12cd9b73dd029c96def94abf526bc79fcd035cd), [`18f3cb6`](https://github.com/EdenAlon23/courtside-hall-manager/commit/18f3cb650c6a5efa2bcdd62751b4c0d71e86d54a)) | Checking the PRD line by line showed that two Must stories were never built. Joining the halves showed that the contract named a field `total` while the API sends `totalCount`, and a later audit that a team could lose its coach by a role change | The stories got [contracts](api-contracts) first, the contract was corrected ([`a45675d`](https://github.com/EdenAlon23/courtside-hall-manager/commit/a45675d26f147188c03a70ac8bd29334e61012f1)), and a new rule blocks that role change ([`353446d`](https://github.com/EdenAlon23/courtside-hall-manager/commit/353446db8e07aacac8208ce7006357b7ae8bbc9e)) |
| 6 | Players book a court ([`cc950a9`](https://github.com/EdenAlon23/courtside-hall-manager/commit/cc950a9942ae358f1bb6bed4bd7991b2ea59772c), [`726c4ee`](https://github.com/EdenAlon23/courtside-hall-manager/commit/726c4eeea3997178366682c834790e865c15351f)) | The [contract](api-contracts/player-booking.md) opened booking to everyone signed in. The review showed that anyone using the public demo logins could then see and change real people's bookings | The contract got rules for demo accounts ([`5c64bad`](https://github.com/EdenAlon23/courtside-hall-manager/commit/5c64bad8f210dab8d79c915c55c1728338bbda04)), and a [second one](api-contracts/demo-privacy.md) hides real teams, rosters and messages from them too ([`0ce6149`](https://github.com/EdenAlon23/courtside-hall-manager/commit/0ce6149b538e0e225d8e050d780c64ee0c4886f5)) |

Later rounds are in [`docs/qa`](qa) (audits and their fixes) and the [development log](subagent-development.md).
