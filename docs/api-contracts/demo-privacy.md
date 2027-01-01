# API contract: demo accounts never see real people's details

The demo passwords are public, so whatever a demo account can read, anyone can. Bookings were closed on 1.1.2027
([player-booking](player-booking.md), "Added after the review"). This closes teams, rosters and messages. Real admins and coaches keep
exactly the access they have today.

**Demo account:** `CurrentUser.IsSharedDemo` (the `cs_demo` claim). **Demo team:** its coach is a demo account.
**Fictional player:** the phone, and the guardian's phone if there is one, start with `+972500000`, the block the seeder uses (nobody real
has one), and there is no e-mail, no birth date, and no guardian name without a guardian phone.

## Rules for a demo account

1. **Only demo teams exist for it.** A real team is missing from every list and is `404` by id, for reading and for writing: team, roster,
   import, events, answers, RSVP report, games, image changes, AI drafts, messages. The same check in one place (`TeamAccess`), and in
   the queries behind the lists. A demo player who is on a real team still sees that team, without the coach's phone.
2. **Coaches:** `GET /teams/coaches` returns only demo accounts, and a team can be given only to one of them (the usual `400` on
   `coachUserId`).
3. **Messages:** the history and the delivery details show only messages sent by a demo account, to a demo team or with no team. A direct message can
   go only to players on demo teams. Delivery details also mask e-mail addresses, and list only
   recipients who are on a demo team now.
4. **Contact details in a demo team:** a visitor may have typed a real person's number there. For a player who is not fictional, every
   reply with a roster entry has `contactHidden: true`, the phone as `PhoneNumbers.Mask` gives it, and `email`, `birthDate`, `guardianName`
   and `guardianPhoneE164` null. Changing such a player's details (`PUT /teams/{id}/players/{playerId}`) is `403` with "The demo account
   can't change the details of players that other people added." (Hebrew by `Accept-Language`). Jersey, role and removing from the team still work.
   Import replies echo only what the caller just sent, and stay as they are.
   - The same `403` protects a card connected to an app account (`hasAppAccount: true`), also when its details are fictional and
     `contactHidden` is `false`.
   - The duplicate checks (adding a player, importing a file) skip players whose contact is hidden, so "already on the team" never confirms a
     guessed number.
5. **Bookings:** a booking of a team that is not a demo team counts as a real person's booking, also when a demo account made it: no booker,
   notes or reason, `canEdit: false`, and `403` on every change.
6. **Personal data export** (`GET /me/data`): the player card is masked like a roster entry with `contactHidden`. Messages sent to a team that
   is not a demo team are left out, and that team's bookings come without notes and reason.

For everyone: `POST /auth/register` with an address that ends in `@courtside.demo` (any case) is `400` on `email`, "This e-mail address can't be
used to sign up." (Hebrew by `Accept-Language`), whether or not the account exists. Only the seeder creates demo accounts.

For every other account `contactHidden` is `false` and nothing changes.

## Left open on purpose

- A demo admin still sees a real team's name and color on its bookings, and the full names of players that visitors add to demo teams.
- The demo player's own inbox shows whatever was sent to that shared account.
- A demo account gets `409` for a team name that a real team already has.

## Response

`RosterEntryDto` gets one new field: `"contactHidden": false`.

## Screen

- The player card with `contactHidden` shows the masked number as plain text, without the call and WhatsApp links and without the edit
  button, and a short note: **פרטי הקשר מוסתרים בחשבון הדמו** / "Contact details are hidden in the demo account".
- Everything else stays. An old server that does not send the field counts as `false`.
