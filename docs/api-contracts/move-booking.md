# API contract: moving a booking

The server could already change a booking, but no screen offered it: a coach had to cancel and book again. The live check on
30.12.2026 also showed that a move left the team's practice at the old time, so players would come at the wrong hour.
`backend-developer` and `frontend-developer` build from this file in parallel.

## Endpoint (exists, rules change)

`PATCH /api/v1/bookings/{id}`

```json
{ "courtId": "…", "startLocal": "2027-01-04T20:00:00", "durationMinutes": 120, "notes": null, "area": "Full" }
```

| Status | When |
|---|---|
| `200` | Moved. The body is the updated `BookingDto` |
| `400` | Closed hours, off the grid, in the past, court cannot be split. The keys are the same as in `POST /bookings` |
| `404` | Not found, or the caller may not manage it |
| `409` | The slot is taken (same body as `POST /bookings`, with `alternatives`), the booking was cancelled or has started, or rule 3 |

## Rules

1. The price is computed again for the new time, court and area. Payments already recorded stay.
2. The practice linked to the booking (`TeamEvent.BookingId`) moves with it, in the same transaction. A practice that had exactly the
   booking's old times gets the new times. A practice whose times the coach edited shifts by the same amount as the booking's start,
   and gets the booking's times if it would fall outside the booking. If the **practice's** start changed, the players' answers are
   deleted, because "going on Monday" says nothing about Thursday. A cancelled event is left alone.
3. **No way around the cancellation policy.** A coach cannot move a `Confirmed` booking that starts in less than `cancellationHours`:
   `409` "Too close to the start to move this booking. Ask the hall manager." An admin can. A `Pending` booking can always be moved.
4. **No way around approval.** If the hall requires approval, a coach who changes the court, area, start or length of a `Confirmed`
   booking gets it back as `Pending`. Changing only the notes keeps the status.
5. `notes` replaces the stored notes, so the client sends the current ones.

## Additions after the review (30.12.2026)

- **An answer belongs to the time the player saw.** `PUT /api/v1/events/{id}/rsvp` (existing route) takes an optional `startUtc` next
  to `status`. If it is not the event's current start: `409` "The time of this event has changed. Check the new time and answer
  again." Answering and moving lock the event row, so an answer cannot slip in during a move. The client always sends `startUtc`, and
  on `409` rolls back, shows the message and reloads.
- **An admin approves what was on the screen.** `BookingDto` has `version` (a number that changes whenever the booking changes).
  `POST /api/v1/bookings/{id}/approve` (existing route) takes an optional query parameter `version`; if it is out of date: `409` "This
  booking changed since you opened it. Check it again." The client always sends it, and on `409` shows the message and reloads.
- **Money does not disappear.** Rejecting a booking that has payments returns `409` "This booking has payments. Approve it, or move it
  to another time." It can still be cancelled.
- **The team decides who manages a booking.** A booking with a team is managed by an admin or the team's current coach, not by whoever
  made it. Without a team, by an admin or the person who made it.
- Known limit: with approval on, moving a confirmed booking makes it `Pending`, and cancelling a `Pending` booking is never "late".

## Screen

- "שינוי מועד" on the booking card in `/bookings`, for a booking that `canEdit`, is `Pending` or `Confirmed`, and has not started.
- A dialog with date, court, start time, length and, on a court that can be split, the area. It opens with the current values.
- Times that are taken on the chosen date are marked, but the booking's own slot counts as free.
- It says before saving that the team's practice moves too and that players will be asked to answer again.
- A conflict shows the server's alternatives, and choosing one fills the form, as in the booking dialog.
- After saving, a success notice gives the new date, time, court and price.
