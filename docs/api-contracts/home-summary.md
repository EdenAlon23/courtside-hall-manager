# API contract: personal home page

The shared contract for the page a signed-in user lands on. Until now everyone landed on the marketing page after signing in and
had to look for their own work. `backend-developer` and `frontend-developer` build from this file in parallel.

## Endpoint

`GET /api/v1/me/home`

| Status | When |
|---|---|
| `200` | Any signed-in user |
| `401` | Not signed in |

## Response

```json
{
  "date": "2026-12-30",
  "unreadMessages": 1,
  "nextEvent": { "…": "TeamEventDto, exactly as in GET /events/mine" },
  "eventsAwaitingMyAnswer": 2,
  "todayBookings": [ { "…": "BookingDto, exactly as in GET /bookings" } ],
  "coach": { "teamCount": 2, "upcomingBookings": 4, "missingAnswers": 9 },
  "admin": {
    "pendingApprovals": 0,
    "outstandingTotal": 1760.0,
    "outstandingCount": 5,
    "todayUtilization": 0.21,
    "weekUtilization": 0.14
  }
}
```

## Rules

1. `date` is today in the hall time zone. "Next 7 days" means from now until 7 days from now.
2. `unreadMessages` counts the caller's unread in-app messages (the ones `GET /me/inbox` lists as unread). 0 without a player card.
3. `nextEvent` is the first event from `GET /events/mine` that is not cancelled and has not ended, within the next 30 days. `null` if
   there is none. `myRsvp` is the caller's own answer.
4. `eventsAwaitingMyAnswer`: events of the caller's teams **as a player** that start in the next 7 days, are not cancelled and have no
   answer from the caller. 0 without a player card.
5. `todayBookings`: `Pending`, `Confirmed` and `Completed` bookings of `date` that the caller may see in `GET /bookings`, by start time,
   then court order. For a player: the private bookings they made
   themselves (since [player-booking](player-booking.md); before that always `[]`).
6. `coach` is `null` unless the role is `Coach`. `teamCount`: active teams they coach. `upcomingBookings`: active bookings they may see
   that start in the next 7 days. `missingAnswers`: over their teams' events in the next 7 days, the number of roster places without
   an answer.
7. `admin` is `null` unless the role is `Admin`. `pendingApprovals`: `Pending` bookings that have not started. `outstandingTotal` and
   `outstandingCount`: the same numbers as `GET /reports/outstanding-payments`. The utilizations are the `total.utilization` of
   `GET /reports/utilization` for today, and for today and the 6 days after it.
8. The numbers come from the existing services and rules. No rule is written a second time.

## Screen

`/` shows the marketing page to visitors and the personal page to a signed-in user.

- A greeting with the first name and today's date.
- **Player**: the next event as the main card with the going / maybe / not going buttons right there, then how many more events wait for
  an answer (link to `/schedule`), unread messages (link to `/inbox`), a "book a court" button and their next bookings.
- **Coach**: today's bookings, the next event, and tiles: bookings this week (`/bookings`), missing answers (`/teams`), teams (`/teams`).
- **Admin**: tiles for waiting approvals (`/bookings`), open debts (`/admin/payments`), utilization today and this week
  (`/admin/utilization`), and today's bookings by court. Shortcuts to users, settings and the audit log.
- Clear loading, error and empty states. An empty day offers the next useful step (book a court).
- If the server does not have the endpoint yet, the page still shows the greeting and the shortcuts.
