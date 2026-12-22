# API contract: RSVP report for a team

The shared contract for an extension of stories D3 and D4 of the [PRD](../system-spec/04-prd.md): the coach already sees who
answered one event, and now also sees who tends to come, and who tends not to answer, over a period. This report is not in the
original PRD. `backend-developer` and `frontend-developer` build from this file in parallel.

The numbers are the answers that players gave before the event. The app does not record who actually came, and the screen says so.

## Endpoint

`GET /api/v1/teams/{id}/rsvp-report?from=2026-11-22&to=2026-12-22`

| Parameter | Type | Rule |
|---|---|---|
| `from`, `to` | date `YYYY-MM-DD`, hall-local | Required. Both days are included. `to` is not before `from`. At most 366 days. |

| Status | When |
|---|---|
| `200` | The coach of the team, or an admin |
| `400` | A date is missing or invalid. For a bad order or a range that is too long, the error key is `to` |
| `401` / `403` | Not logged in / player |
| `404` | The team does not exist, or the caller is neither its coach nor an admin |

## Response

```json
{
  "teamId": "…",
  "from": "2026-11-22",
  "to": "2026-12-22",
  "eventCount": 8,
  "players": [
    {
      "playerId": "…", "fullName": "נועה כהן", "jerseyNumber": 7, "hasAppAccount": true,
      "eventCount": 8, "going": 5, "notGoing": 1, "maybe": 1, "noAnswer": 1,
      "goingRate": 0.625, "answerRate": 0.875
    }
  ]
}
```

- `players` holds everyone on the team today, ordered by `goingRate` from high to low, then by name.
- `going + notGoing + maybe + noAnswer = eventCount` for every player.
- `goingRate` is `going / eventCount` and `answerRate` is `(eventCount - noAnswer) / eventCount`, rounded to 4 digits. Both are `null`
  when the player's `eventCount` is 0.

## Rules

1. Only events of this team that have already started and were not cancelled count. The start decides which day an event belongs to,
   in the hall time zone.
2. A player's own `eventCount` holds only events that started after they joined the team, so a new player is not marked down.
3. The answer that counts is the last one before the event, which is the one that is stored.
4. The response has no phone, email, birth date or guardian details.

## Screen

- A new tab "נוכחות" on the team page, only for someone who can manage the team.
- Range buttons: the last 30 days (default), the last 90 days and the last year, all ending today.
- A table with a row per player: name and jersey number, going, not going, maybe, no answer, and the going rate as a percentage with a
  bar. The numbers are text, and the bar only repeats them.
- A player without an app account cannot answer. The row says so instead of looking like someone who ignores the coach.
- One line explains that these are answers given in advance and not recorded attendance.
- Clear messages for loading, an error, a team without players and a range without events.
