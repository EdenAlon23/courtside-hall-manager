# API contract: utilization report

The shared contract for story B8 of the [PRD](../system-spec/04-prd.md): the hall admin sees how full the hall is by court,
weekday and hour, to find the dead hours. `backend-developer` and `frontend-developer` build from this file in parallel.

## Endpoint

`GET /api/v1/reports/utilization?from=2027-01-01&to=2027-01-31&courtId={guid}`

| Parameter | Type | Rule |
|---|---|---|
| `from`, `to` | date `YYYY-MM-DD`, hall-local | Required. Both days are included. `to` is not before `from`. At most 92 days. |
| `courtId` | GUID | Optional. Must be an active court. |

| Status | When |
|---|---|
| `200` | Admin, including the read-only demo admin |
| `400` | A date is missing or invalid. For a bad order or a range that is too long, the error key is `to` |
| `401` / `403` | Not logged in / coach or player |
| `404` | `courtId` is not an active court |

## Response

```json
{
  "from": "2027-01-01",
  "to": "2027-01-31",
  "total": { "bookedHours": 310.5, "availableHours": 1488, "utilization": 0.2087 },
  "courts": [
    { "courtId": "…", "courtName": "מגרש 1", "bookedHours": 120, "availableHours": 496, "utilization": 0.2419 }
  ],
  "cells": [
    { "dayOfWeek": "Sunday", "hour": 18, "bookedHours": 9.5, "availableHours": 15, "utilization": 0.6333 }
  ]
}
```

- `courts` always lists every active court, in the usual court order, whatever `courtId` is.
- `total` and `cells` cover the court in `courtId`, or all active courts together.
- `cells` are ordered Sunday to Saturday, then by hour. `hour` 18 means 18:00–19:00. There is a cell, also when it is empty,
  for every weekday that occurs in the range and every hour in which the hall is open.
- `utilization` is `bookedHours / availableHours` from 0 to 1, rounded to 4 digits, and 0 when nothing is available. Hours are
  rounded to 2 digits.

## Rules

1. Only `Confirmed` and `Completed` bookings count. Pending ones may be rejected, and a cancelled one left the court free.
2. A half-court booking counts as half: one hour on one half is 0.5 booked hours.
3. A booking is split between the hours it covers: 18:30–20:00 adds 0.5 to hour 18 and 1 to hour 19.
4. Available hours are the opening hours in today's hall settings × days × courts. If the hall opens at 07:30, hour 7 has 0.5.
5. Booked time outside the opening hours is ignored.
6. Weekday and hour are in the hall time zone.
7. Future bookings inside the range count, so the report also works for next week.

## Screen

- Route `/admin/utilization`, admin only, title "דוח ניצולת". It is linked from the top of the payments page (`/admin/payments`).
  It gets no link in the main navigation, which is already full for an admin at 1024 px.
- Range buttons: the last 7 days, the last 30 days (default, both ending today) and the next 7 days (starting today).
- A court filter: all courts, or one.
- The total utilization, a list of courts with their utilization, and a heatmap of weekday by hour. Each heatmap cell shows its
  percentage as text and not only as a color.
- One sentence that names the busiest and the quietest hour of the week in the range.
- Clear messages for loading, an error, and a range without any bookings.

CSV export from the PRD is not part of this contract.
