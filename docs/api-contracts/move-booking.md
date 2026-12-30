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
2. The practice linked to the booking (`TeamEvent.BookingId`) moves with it: start, end and court name, in the same transaction. If
   the start changed, the players' answers are deleted, because "going on Monday" says nothing about Thursday. A cancelled event is
   left alone.
3. **No way around the cancellation policy.** A coach cannot move a `Confirmed` booking that starts in less than `cancellationHours`:
   `409` "Too close to the start to move this booking. Ask the hall manager." An admin can. A `Pending` booking can always be moved.
4. **No way around approval.** If the hall requires approval, a coach who changes the court, area, start or length of a `Confirmed`
   booking gets it back as `Pending`. Changing only the notes keeps the status.
5. `notes` replaces the stored notes, so the client sends the current ones.

## Screen

- "שינוי מועד" on the booking card in `/bookings`, for a booking that `canEdit`, is `Pending` or `Confirmed`, and has not started.
- A dialog with date, court, start time, length and, on a court that can be split, the area. It opens with the current values.
- Times that are taken on the chosen date are marked, but the booking's own slot counts as free.
- It says before saving that the team's practice moves too and that players will be asked to answer again.
- A conflict shows the server's alternatives, and choosing one fills the form, as in the booking dialog.
- After saving, a success notice gives the new date, time, court and price.
