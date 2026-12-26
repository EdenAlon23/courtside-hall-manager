# API contract: user administration

The shared contract for story A2 of the [PRD](../system-spec/04-prd.md), the admin sets roles, and for a safe form of A4: the
**admin** connects a player's account to the player's card. Without the connection a real player cannot see the team's schedule
or messages. It is done by a person, and not automatically by phone number, because the app does not verify phones or e-mails.
`backend-developer` and `frontend-developer` build from this file in parallel.

## Endpoints

All are admin only and closed to the shared demo admin (`403`), like the existing `UsersController`.

| Endpoint | Status |
|---|---|
| `GET /api/v1/users?search=&page=1&pageSize=20` | Exists. The items change to the JSON below |
| `PATCH /api/v1/users/{id}/role` with `{ "role": "Coach" }` | Exists. The response changes to the JSON below |
| `PATCH /api/v1/users/{id}/status` with `{ "isActive": false }` | Exists. The response changes to the JSON below |
| `GET /api/v1/users/{id}/player-candidates?search=` | New. Cards this account can be connected to |
| `PUT /api/v1/users/{id}/player` with `{ "playerId": "…" }` | New. Connects |
| `DELETE /api/v1/users/{id}/player` | New. Disconnects. `204`, also when nothing was connected |

### User (list items, and the response of both `PATCH` and of `PUT`)

```json
{
  "id": "…", "fullName": "…", "email": "…", "phone": "+972501234567",
  "role": "Player", "isActive": true, "isSharedDemo": false,
  "player": { "playerId": "…", "fullName": "…", "teamNames": ["הפועל נוער"] }
}
```

`player` is `null` when no card is connected. The list stays `{ "items": [], "page": 1, "pageSize": 20, "totalCount": 0 }`. The user
JSON of sign-in and of the profile does not change.

### Player candidates

```json
[ { "playerId": "…", "fullName": "…", "phoneMasked": "+97250***4567", "teamNames": ["הפועל נוער"], "phoneMatches": true } ]
```

- Only cards that are not connected to any account and are on at least one team. At most 20.
- `phoneMatches`: the card has the same phone as the account. Those come first, then by name.
- `search` is optional and matches the player's name. Without it, only cards with a matching phone are returned.
- The phone is masked in the same way as in the message delivery report.

## Rules

| Case | Answer |
|---|---|
| The user or the card does not exist, or the card is on no team | `404` |
| The account's role is not `Player` | `409` |
| Changing the role to `Player` while the account coaches an active team | `409`, until the admin assigns another coach |
| The account is a shared demo account | `403` |
| The card is already connected to another account, or the account to another card | `409`, also when two requests arrive together |
| The same connection again | `200` |

1. Connecting and disconnecting are written to the audit log with ids only, no names or phones.
2. Changing the role from `Player` to another role also disconnects the card.
3. Every text the API returns follows `Accept-Language`, like other errors.

## Screen

- Route `/admin/users`, admin only, title "ניהול משתמשים". It is linked from the hall settings page, not from the main navigation.
- Search by name or e-mail, with paging. Each user shows name, e-mail, phone, role, active or not, and the connected player.
- Change the role with a select. Activate or deactivate with a button. Both ask for confirmation first and say what happens: the
  user is signed out, and a deactivated user cannot sign in.
- The admin's own row and shared demo accounts show no actions, with a short reason.
- For a `Player`: "חיבור לכרטיס שחקן" opens a dialog that lists the candidates, marks a matching phone in text, and searches by
  name. It tells the admin to check with the player or the coach first, because the account will see the team's schedule and
  messages. When connected: show the player and teams, and a disconnect button with confirmation.
- The demo admin gets a clear message that this screen is closed in the demo because it shows personal details, and not a
  general error.
- Loading, empty and error states. It works at 360 px without sideways scrolling of the page.
