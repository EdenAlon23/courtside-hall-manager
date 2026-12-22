# API contract: week view of the hall calendar

The shared contract for the week part of stories B2 and D1 of the [PRD](../system-spec/04-prd.md): see at a glance when each
court is free during a week. `backend-developer` and `frontend-developer` build from this file in parallel.

## Endpoint

`GET /api/v1/availability/week?start=2027-01-03&courtId={guid}`

| Parameter | Type | Rule |
|---|---|---|
| `start` | date `YYYY-MM-DD`, hall-local | Required. The response covers this day and the 6 after it. All 7 days must be within 365 days of today. |
| `courtId` | GUID | Required. Must be an active court. |

| Status | When |
|---|---|
| `200` | Anyone, also without login, like the existing `GET /availability` |
| `400` | A parameter is missing, invalid or out of range. For the range, the error key is `start` |
| `404` | `courtId` is not an active court |

## Response

```json
{
  "start": "2027-01-03",
  "courtId": "…",
  "courtName": "מגרש 1",
  "allowsHalfBooking": true,
  "days": [
    {
      "date": "2027-01-03",
      "hours": [ { "hour": 18, "status": "Partial" } ]
    }
  ]
}
```

- `days` always has 7 entries in date order. Every day has the same `hours`: each clock hour in which the hall is open, in order.
- `status` of an hour is one of:
  - `Free`: every slot in it can be booked for the whole court.
  - `Taken`: no slot in it can be booked, not even one half, and at least one booking is in it.
  - `Partial`: something in it can be booked, but not everything.
  - `Unavailable`: nothing in it can be booked and there is no booking in it (it is in the past).

## Rules

1. A slot counts as free or taken by exactly the rules of `GET /availability`. Reuse that logic instead of copying it.
2. No booking details, names or teams are in the response.
3. The bookings of the whole week are read with one query, not one per day.
4. If the hall opens at 07:30, hour 7 covers only 07:30–08:00.

## Screen

- `/calendar` gets a day / week switch at the top. Day is the default and does not change. The choice and the date are kept in the
  URL (`?view=week&date=2027-01-03`), so a reload and the back button work.
- The week starts on Sunday. Buttons for the previous week, the next week and this week, with the date range as text.
- One court at a time, with the same way to pick a court as elsewhere on the page or a simple select.
- A real table: weekdays as columns, hours as rows, both as headers. Each cell shows its status as text or a clear symbol with
  screen reader text, and not only as a color. A legend explains them. The past is visibly muted.
- Clicking a `Free` or `Partial` cell, or a day header, opens the day view of that date with that court selected.
- It works at 360 px: the table may scroll inside its own container, and the page itself may not scroll sideways.
- Loading and error states like those of the day view.
