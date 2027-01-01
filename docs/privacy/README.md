# Privacy compliance

How Courtside meets the Israeli Privacy Protection Law (including Amendment 13, in force since 14.8.2025), the Privacy Protection (Data Security) Regulations 2017 and the Communications Law (section 30A). The full audit is in the project's Claude Doc "Courtside: בדיקת עמידה ברגולציית פרטיות" (21.12.2026). This is an engineering mapping, not legal advice.

| Requirement | Where it lives |
|---|---|
| Notice at collection (section 11) | `/privacy` page (`frontend/src/pages/PrivacyPage.tsx`), linked from the footer, the sign-up form and the add-player form |
| Sign-up accepts the notice | `RegisterRequest.AcceptedPrivacyPolicy` must be true; stored in `Users.PrivacyAcceptedAt` |
| Players the coach enters (no account) | The coach confirms the player or a parent was told (`AddPlayerToTeamRequest.PrivacyNoticeGiven`, stored in `Players.PrivacyNoticeAt`) |
| SMS/WhatsApp consent, incl. minors | `Players.ConsentMessaging`, `ConsentAt`, `ConsentGivenBy` (Player/Guardian), `ConsentRecordedByUserId` |
| Right of access (section 13) | `GET /api/v1/me/data` → "Download my data (JSON)" on the profile page, including the notes written on bookings |
| Right to correction (section 14) | `PUT /api/v1/auth/me` (name, phone); the coach edits player cards |
| Deletion | `POST /api/v1/me/delete` (password required): account anonymized, sessions and AI logs deleted, own player card deleted or unlinked, upcoming private bookings cancelled and the free text on private bookings cleared. Removing a player from their last team hard-deletes the card and its delivery rows |
| Public demo logins | Their passwords are public, so they never see real people's teams, rosters, contact details, messages or names on bookings ([contract](../api-contracts/demo-privacy.md)) |
| Retention | `RetentionWorker` → `DataRetentionService`: expired refresh tokens (+ IP) after 30 days, messages after 12 months, AI usage after 90 days, orphan player cards after 30 days. Bookings/payments: 7 years, anonymized on account deletion |
| Data minimization for AI | No phone numbers sent to Claude; prompt text never stored (`AiUsageLog` keeps counts only) |
| Security (basic level) | Argon2id, hashed rotating refresh tokens, HTTPS + HSTS + strict CSP, role-based access (`TeamAccess.CanManage`) |

| Access logging (reg. 10) | `AuditLogs` table, append-only (Postgres trigger `TR_AuditLogs_AppendOnly` blocks UPDATE, and DELETE of rows younger than 12 months). `IAuditTrail` records sign-in (success, failure, lockout), profile/password changes, role/status changes, connecting an account to a player card, roster views, player add/update/remove, roster imports (team and number of players only), messages sent, data export/deletion and audit-log views. Admins read it at `/admin/audit` (`GET /api/v1/audit`); demo accounts can't. Kept 12 months |
| Backup (reg. 17) | `.github/workflows/db-backup.yml`, weekly: `pg_dump` → AES-256 (gpg) → verified with `pg_restore --list` → artifact kept 56 days. Neon PITR (last 6 hours) on top. See [backup-and-restore.md](backup-and-restore.md) |

## Documents

| Document | Regulation |
|---|---|
| [database-definitions.md](database-definitions.md) — מסמך הגדרות מאגר | Data Security Regs, reg. 2 |
| [security-procedure.md](security-procedure.md) — נוהל אבטחת מידע | reg. 4 |
| [incident-response.md](incident-response.md) — נוהל טיפול באירוע אבטחה | reg. 11 |
| [processors.md](processors.md) — מעבדי מידע ו-DPA | reg. 15, transfer abroad |
| [backup-and-restore.md](backup-and-restore.md) — גיבוי ושחזור | reg. 17 |

Open actions for the database owner: decide on Vercel Hobby vs Pro for DPA coverage (see processors.md); keep PDF copies of the DPAs outside the public repo.
