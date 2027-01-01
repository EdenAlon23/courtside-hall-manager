# API contract: anyone signed in can book a court

Eden's request (1.1.2027): a **player** wants to book by pressing an hour or a range of hours, a clear "book a court" button, and a
press on a court that shows when it is free and lets them book it. Until now only coaches and admins could book, and a player saw the
free hours as plain text. `backend-developer` and `frontend-developer` build from this file in parallel.

## Permissions

| Endpoint | Before | Now |
|---|---|---|
| `POST /api/v1/bookings` | Coach, Admin | every signed-in user |
| `POST /api/v1/bookings/preview` | (new) | every signed-in user |
| `PATCH /api/v1/bookings/{id}` | Coach, Admin | every signed-in user, own bookings only |
| `POST /api/v1/bookings/{id}/cancel` | Coach, Admin | every signed-in user, own bookings only |
| `GET /api/v1/bookings`, `GET /api/v1/bookings/{id}` | a player always got `[]` / `404` | a player gets their own bookings |
| series, approve, reject, payments, AI, reports | | unchanged; a player still gets `403` |

`401` without a sign-in, everywhere.

## Rules for a player

1. A player books only privately: a `teamId` gives `400` with the key `teamId` ("Team not found or not yours."), also when the player
   belongs to that team or still appears as its coach after losing the coach role.
2. A player sees and manages only bookings without a team that they made themselves. Anything else is `404`, and is missing from lists.
3. **At most 5 upcoming bookings.** Registration is open to everyone, so one account must not be able to fill the hall. Creating a
   booking while the player has 5 active ones (`Pending` or `Confirmed`) that have not started gives `409` with the message "You
   already have 5 upcoming bookings. Cancel one, or wait until one has passed." (Hebrew by `Accept-Language`, like other messages.)
   It is an ordinary conflict, not `/booking-conflict`. Requests sent at the same moment cannot pass the limit together. Moving a
   booking is not limited. Coaches and admins have no limit.
4. Everything else is the same as for a coach: opening hours, the grid, minimum length, price, approval (`requiresApproval`),
   no overlap, late cancellation, and no moving in the last `cancellationHours`.
5. Deleting an account (`POST /api/v1/me/delete`) cancels that person's upcoming active bookings that have no team, so that an account
   that no longer exists does not hold a court. The late-cancellation flag follows the usual rule. The rows stay, as before.

## New endpoint: the price before booking

`POST /api/v1/bookings/preview`, with the same body as `POST /api/v1/bookings`. It saves nothing. `200`:

```json
{
  "courtId": "…", "courtName": "מגרש 1", "area": "Full", "teamId": null, "teamName": null,
  "startLocal": "2027-01-05T18:00:00", "endLocal": "2027-01-05T20:00:00", "durationMinutes": 120,
  "price": 440.00, "initialStatus": "Confirmed", "isAvailable": true, "alternatives": []
}
```

This is the existing `BookingPreviewDto`. `400` has the same keys as creating.
A taken slot is `200` with `isAvailable: false` and `alternatives`, not `409`. The limit in rule 3 is checked only when creating.

## Added after the review

**Privacy from the demo accounts.** The demo admin's password is public, and now anyone can register and book. So for a demo account
(the `cs_demo` claim), a booking made by someone who is not a demo account:

- is returned everywhere with `bookedByName` "אורח" / "Guest" (by `Accept-Language`), `bookedByUserId` all zeros, and `notes` and
  `cancellationReason` null. The same goes for personal names in the outstanding-payments report and in every other reply that names
  the booker. Court, times, status and amounts stay.
- cannot be changed: move, cancel, approve, reject and payments give `403` with the message "The demo account can't change bookings
  made by other people." (Hebrew by `Accept-Language`).

**The shared demo player.** All visitors share `player@courtside.demo` and its 5 bookings. The demo schedule refresh cancels its
private bookings that were made more than 2 hours ago and have not started, so that the next visitor can try booking. The refresh runs
after every start of the server and every 6 hours. These cancellations are never marked late.

**Whole minutes.** `startLocal` must be a whole minute exactly; any fraction of a second is `400`, as a fraction would block the next
slot.

**Free text and deletion.** Deleting an account clears `notes` and `cancellationReason` on all of that person's private bookings, and the
personal data export includes both.

**Private series** lock and re-check the person's account like a single private booking, so that none is left on a deleted account.

## Screens

**Choosing hours** (day view of `/calendar`, and the court window below). The same for players, coaches, admins and visitors:

- A free hour is a button. The first press selects it, with the hall's minimum length (18:00 → 18:00–19:00).
- A press on a later free hour of the same court extends the selection to include that slot (18:00, then 20:30 → 18:00–21:00). A press
  on an earlier hour, on another court, or across a taken slot starts a new selection there. A press on the selected start clears it.
- The longest selection is 8 hours. If the minimum length does not fit before a taken slot or closing time, that start cannot be chosen.
- Where only one half is free, the selection is of that half. All the slots of a range must be free in the same area.
- The selected hours are marked by more than color (`aria-pressed`, a check mark), and a bar that stays on the screen says what is
  selected ("מגרש 1 · 18:00–20:00 · שעתיים") with **להזמנה** and **ניקוי**. It must not hide behind the phone's bottom navigation.
- A short line above the hours explains it: press an hour, and another one to choose a range.
- **להזמנה** opens the booking form with everything filled in, so an hour, להזמנה and the confirmation are the whole booking.

**The booking form** shows the price from `preview` for the current values ("מחיר: 440 ₪"), and says when a manager must approve. A
player does not see the team field or "create a practice". After a conflict, the server's alternatives work as today.

**"Book a court" button** (**הזמנת מגרש**), for every role, and for visitors through the login page:

- Home page: a prominent button for a player, and in the shortcuts. Calendar: next to the day/week switch. Courts page: at the top.
- It opens the booking form on the first free time of the chosen day, or of the next day when nothing is left.

**Pressing a court** opens the court window: a day picker, the free hours with the same selection, and the way to book. It works from
the court pictures in the calendar (exists), from every card on `/courts`, and from every court on `/hall`. On `/courts`, edit and
delete stay separate buttons.

**Visitors** see the same and can select. Their button says "התחברו כדי להזמין", and after signing in or registering they return to the
calendar with the form already open on what they chose. For that, `/calendar` accepts
`?court=<id>&date=<YYYY-MM-DD>&book=<HH:mm>&minutes=<n>&area=<Full|HalfA|HalfB>`, and `book=new` for the button. Invalid values are
ignored. The booking parameters leave the address once the form has opened, so that a reload does not open it again.

**My bookings.** `/bookings` opens for players, as "ההזמנות שלי", with a link in the navigation (header and the phone's "more"; the
phone bar stays as it is). Cancelling and moving work as for a coach. The player's home page lists their next bookings (up to 3).

## English

Every new text has an English version. In English mode no Hebrew may remain on any page, for any role, including court names,
the demo data, messages from the server and the hints of the AI box.
