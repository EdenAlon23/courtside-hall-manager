# API contract: demo accounts never see real people's details

The demo passwords are public, so whatever a demo account can read, anyone can. Bookings were closed on 1.1.2027
([player-booking](player-booking.md), "Added after the review"). This closes teams, rosters and messages. Real admins and coaches keep
exactly the access they have today.

**Demo account:** `CurrentUser.IsSharedDemo` (the `cs_demo` claim). **Demo team:** its coach is a demo account.
**Fictional player:** a phone number starting with `+972500000`, the block the seeder uses; nobody real has one.

## Rules for a demo account

1. **Only demo teams exist for it.** A real team is missing from every list and is `404` by id, for reading and for writing: team, roster,
   import, events, answers, RSVP report, games, image changes, AI drafts, messages. The same check in one place (`TeamAccess`), and in
   the queries behind the lists. A demo player who is on a real team still sees that team, without the coach's phone.
2. **Coaches:** `GET /teams/coaches` returns only demo accounts, and a team can be given only to one of them (the usual `400` on
   `coachUserId`).
3. **Messages:** the history and the delivery details show only messages sent by a demo account, to a demo team or with no team. A direct message can
   go only to players on demo teams. Delivery details also mask e-mail addresses.
4. **Contact details in a demo team:** a visitor may have typed a real person's number there. For a player who is not fictional, every
   reply with a roster entry has `contactHidden: true`, the phone as `PhoneNumbers.Mask` gives it, and `email`, `birthDate`, `guardianName`
   and `guardianPhoneE164` null. Changing such a player's details (`PUT /teams/{id}/players/{playerId}`) is `403` with "The demo account
   can't change the details of players that other people added." (Hebrew by `Accept-Language`). Jersey, role and removing from the team still work.
   Import replies echo only what the caller just sent, and stay as they are.

For everyone else `contactHidden` is `false` and nothing changes.

## Response

`RosterEntryDto` gets one new field: `"contactHidden": false`.

## Screen

- The player card with `contactHidden` shows the masked number as plain text, without the call and WhatsApp links and without the edit
  button, and a short note: **פרטי הקשר מוסתרים בחשבון הדמו** / "Contact details are hidden in the demo account".
- Everything else stays. An old server that does not send the field counts as `false`.
