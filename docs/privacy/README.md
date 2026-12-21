# Privacy compliance

How Courtside meets the Israeli Privacy Protection Law (including Amendment 13, in force since 14.8.2025), the Privacy Protection (Data Security) Regulations 2017 and the Communications Law (section 30A). The full audit is in the project's Claude Doc "Courtside: בדיקת עמידה ברגולציית פרטיות" (21.12.2026). This is an engineering mapping, not legal advice.

| Requirement | Where it lives |
|---|---|
| Notice at collection (section 11) | `/privacy` page (`frontend/src/pages/PrivacyPage.tsx`), linked from the footer, the sign-up form and the add-player form |
| Sign-up accepts the notice | `RegisterRequest.AcceptedPrivacyPolicy` must be true; stored in `Users.PrivacyAcceptedAt` |
| Players the coach enters (no account) | The coach confirms the player or a parent was told (`AddPlayerToTeamRequest.PrivacyNoticeGiven`, stored in `Players.PrivacyNoticeAt`) |
| SMS/WhatsApp consent, incl. minors | `Players.ConsentMessaging`, `ConsentAt`, `ConsentGivenBy` (Player/Guardian), `ConsentRecordedByUserId` |
| Right of access (section 13) | `GET /api/v1/me/data` → "Download my data (JSON)" on the profile page |
| Right to correction (section 14) | `PUT /api/v1/auth/me` (name, phone); the coach edits player cards |
| Deletion | `POST /api/v1/me/delete` (password required): account anonymized, sessions and AI logs deleted, own player card deleted or unlinked. Removing a player from their last team hard-deletes the card and its delivery rows |
| Retention | `RetentionWorker` → `DataRetentionService`: expired refresh tokens (+ IP) after 30 days, messages after 12 months, AI usage after 90 days, orphan player cards after 30 days. Bookings/payments: 7 years, anonymized on account deletion |
| Data minimization for AI | No phone numbers sent to Claude; prompt text never stored (`AiUsageLog` keeps counts only) |
| Security (basic level) | Argon2id, hashed rotating refresh tokens, HTTPS + HSTS + strict CSP, role-based access (`TeamAccess.CanManage`) |

Still open (documents, not code): database definitions document, security procedure, incident-response procedure, processor list with DPAs (Neon, Render, Vercel, Anthropic). Not built yet: the audit log and weekly encrypted backup described in spec 03 §3.3–3.4.
