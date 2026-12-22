# API contract: roster import from CSV

The shared contract for story C3 of the [PRD](../system-spec/04-prd.md): a coach adds a whole team from one file instead of
typing up to 15 players by hand. `backend-developer` and `frontend-developer` build from this file in parallel.

## Endpoint

`POST /api/v1/teams/{id}/players/import?dryRun=true`, `multipart/form-data`

| Input | Type | Rule |
|---|---|---|
| `file` | form file | Required. CSV in UTF-8, with or without a BOM. At most 64 KB. 1 to 100 player rows. |
| `privacyNoticeGiven` | form boolean | Must be `true` when `dryRun` is `false`: the coach confirms that the players or their guardians were told about the data. |
| `dryRun` | query boolean | Default `false`. `true` checks everything and saves nothing. |

| Status | When |
|---|---|
| `200` | The file was read. `rows` says what is wrong with each row, if anything. |
| `400` | The file itself cannot be used: missing, too large, not UTF-8, no player rows, over 100 rows, or a required column is missing or appears twice (error key `file`). Also when the notice is not confirmed (error key `privacyNoticeGiven`). |
| `401` / `403` | Not logged in / player |
| `404` | The team does not exist, or the caller is neither its coach nor an admin |

## File

The first line holds the column names, in any order, in Hebrew or English. Case and outer spaces do not matter. Unknown columns
are ignored.

| Column | Hebrew | English | Required |
|---|---|---|---|
| Full name | `שם מלא` | `full name` | Yes |
| Phone | `טלפון` | `phone` | Yes |
| Jersey number | `מספר חולצה` | `jersey number` | No |
| Email | `אימייל` | `email` | No |
| Birth date | `תאריך לידה` | `birth date` | No. `dd/MM/yyyy` or `yyyy-MM-dd` |
| Guardian name | `שם הורה` | `guardian name` | No |
| Guardian phone | `טלפון הורה` | `guardian phone` | No |

The separator is a comma or a semicolon, whichever the first line uses. Quoted fields follow RFC 4180: a quoted field may hold
separators, line breaks and doubled quotes. Rows with only empty fields are skipped and do not count.

Excel drops the leading zero of a phone number. `501234567` is accepted and becomes `+972501234567`.

## Response

```json
{
  "dryRun": true,
  "saved": false,
  "totalRows": 2,
  "validRows": 1,
  "importedCount": 0,
  "rows": [
    { "line": 2, "fullName": "נועה כהן", "phone": "+972501234567", "jerseyNumber": 7, "errors": [] },
    { "line": 3, "fullName": "דן לוי", "phone": "12", "jerseyNumber": 7,
      "errors": [ { "field": "phone", "message": "…" }, { "field": "jerseyNumber", "message": "…" } ] }
  ]
}
```

- `rows` are in file order. `line` is the line in the file where the row starts; the header is line 1.
- `phone` is normalized when it is valid and as written when it is not. `jerseyNumber` is `null` when it is missing or not a number.
- `field` is one of `fullName`, `phone`, `jerseyNumber`, `email`, `birthDate`, `guardianName`, `guardianPhone`.
- `message` is in the language of `Accept-Language`, like all other server messages.

## Rules

1. All or nothing: players are saved, in one transaction, only when `dryRun` is `false` and no row has an error. Otherwise nothing is
   saved, `saved` is `false` and `importedCount` is 0. Uploading a corrected file again therefore never creates duplicates.
2. Each field follows the same rules as adding one player by hand.
3. A jersey number that is taken on the team, or used by an earlier row in the file, is an error on the later row.
4. A row with the same name and phone as a player on the team, or as an earlier row, is an error on `fullName`. The same phone with
   another name is fine: siblings often share a parent's phone.
5. Every imported player has the role `Player` and **no consent to messages**. Consent is personal, so the coach records it per player.
6. The response never says that a phone number belongs to a player on another team.
7. A saved import is written to the audit log as one entry with the team and the number of players, without names or phones.

## Screen

- A button "ייבוא מקובץ" next to the button that adds a player, on the roster tab of the team page. It opens a dialog.
- The dialog offers a template to download, with the Hebrew columns (English in English mode) and one made-up example row. The template
  has a BOM so that Excel shows Hebrew correctly.
- Choosing a file runs the dry run at once and shows a table: line, name, phone, jersey number and status. A row with errors shows them
  as text. A summary says how many rows are fine.
- The import button is enabled only when every row is fine and the privacy checkbox is ticked. The checkbox text matches the one in
  the dialog that adds a player.
- The dialog says that imported players start without consent to messages.
- After the import the roster refreshes and a success message says how many players were added.
