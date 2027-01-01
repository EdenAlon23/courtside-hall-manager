# 03 · אפיון Design Level — Courtside

מסמך זה מגדיר את הארכיטקטורה, השירותים החיצוניים, ה-API, מסד הנתונים, אופן שמירת המידע ואבטחת המידע, כולל לוח זמנים של סריקות אבטחה.

---

## 1. ארכיטקטורה כללית

```
 ┌──────────────────────────┐        HTTPS         ┌───────────────────────────────┐
 │  Browser (mobile-first)  │ ───────────────────▶ │  Vercel                       │
 │  React + TS (SPA)        │                      │  - static SPA                 │
 └──────────────────────────┘                      │  - rewrite /api/* ──┐         │
                                                   └─────────────────────┼─────────┘
                                                                         │ HTTPS
                                                   ┌─────────────────────▼─────────┐
                                                   │  Render (Docker)              │
                                                   │  ASP.NET Core 10 Web API      │
                                                   │  ┌─────────┐ ┌─────────────┐  │
                                                   │  │ API     │→│ Services    │  │
                                                   │  └─────────┘ └──────┬──────┘  │
                                                   │        ┌────────────▼──────┐  │
                                                   │        │ Data (EF Core)    │  │
                                                   │        └────────────┬──────┘  │
                                                   │  BackgroundService: │ Outbox  │
                                                   └──────┬──────────────┼─────────┘
                                                          │              │ TLS (Npgsql)
              ┌───────────────┬───────────────┬──────────┘     ┌────────▼─────────┐
              ▼               ▼               ▼                │ Neon             │
        Anthropic API     Resend (email)  Twilio / WhatsApp    │ PostgreSQL 15+   │
        (Claude)                          Cloud API            └──────────────────┘
```

### 1.1 למה Vercel rewrite ולא קריאה ישירה ל-Render?
ה-Frontend קורא ל-`/api/*` באותו דומיין, ו-Vercel מעביר (rewrite) את הבקשה ל-Render. היתרונות:
- **Same-origin:** ה-Refresh Token נשמר בעוגיית `HttpOnly; Secure; SameSite=Strict`. בלי rewrite היינו צריכים `SameSite=None` (דומיינים שונים), שחושף יותר ל-CSRF.
- **CORS פשוט:** ה-API מאפשר רק את מקור ה-Vercel (וגם את `localhost` בפיתוח), כרשימה סגורה.
- **URL אחד לבודקים.**

### 1.2 Backend: Clean Architecture (4 פרויקטים)

| שכבה | פרויקט | אחריות | תלויות |
|---|---|---|---|
| Core | `Courtside.Core` | Entities, Enums, Value Objects, ממשקים (`IBookingRepository`, `INotificationSender`, `IAiAssistant`, `IClock`), DTOs, חריגות דומיין | אין |
| Data | `Courtside.Data` | `CourtsideDbContext`, קונפיגורציות Fluent API, Migrations, מימושי Repository, `UnitOfWork` | Core, EF Core, Npgsql |
| Services | `Courtside.Services` | לוגיקה עסקית (`BookingService`, `TeamService`, `MessagingService`, `AiBookingService`), ולידציה (FluentValidation), מימושי ספקים חיצוניים (Resend, Twilio, Claude) | Core |
| API | `Courtside.Api` | Controllers דקים, Auth/JWT, Middleware (שגיאות, Rate Limiting, Security Headers), DI Composition Root, Swagger | Core, Services, Data (רק לרישום DI) |

**למה Services לא ניגש ל-DbContext ישירות?** כך הלוגיקה העסקית נבדקת ביחידה עם Repository מדומה, ומעבר DB (למשל מ-Supabase ל-Azure SQL) לא נוגע בלוגיקה. ספקים חיצוניים (SMS, LLM) יושבים מאחורי ממשקים ב-Core מאותה סיבה: בדמו מזריקים `SimulatedNotificationSender`, ובייצור `TwilioSmsSender`, בלי לשנות שורת לוגיקה (עקרון D של SOLID).

### 1.3 Frontend

| נושא | בחירה | למה |
|---|---|---|
| Build | Vite + React 19 + TypeScript (`strict: true`, `noUncheckedIndexedAccess`) | מהיר, סטנדרטי, פריסה טבעית ל-Vercel |
| Routing | React Router | SPA פשוט |
| Server state | TanStack Query | Cache, retry, invalidation אחרי mutation (למשל רענון יומן אחרי הזמנה) |
| Forms + ולידציה | React Hook Form + Zod | סכמות Zod משקפות את ה-DTOs ואת חוקי FluentValidation בשרת |
| UI | Tailwind CSS + קומפוננטות משלנו (Headless) | שליטה מלאה ב-RTL וב-Mobile-First |
| יומן | FullCalendar (חבילות הליבה, רישיון MIT) | תצוגות יום/שבוע, תמיכה ב-RTL ובעברית |
| i18n | עברית כברירת מחדל, `dir="rtl"` | קהל יעד ישראלי |

```
frontend/src/
├── components/      # UI לשימוש חוזר (Button, Modal, CourtSlot, PlayerCard)
├── pages/           # מסכים (CalendarPage, TeamsPage, TeamDetailsPage, MessagesPage, LoginPage)
├── services/        # קריאות API בלבד (apiClient.ts, bookingService.ts, teamService.ts, aiService.ts)
├── hooks/           # useBookings, useTeam ... (TanStack Query, מחברים services ל-UI)
├── models/          # Interfaces שמשקפים DTOs של השרת (BookingDto, TeamDto ...)
├── schemas/         # סכמות Zod לטפסים
├── utils/           # עזרי תאריכים (Asia/Jerusalem), פורמט טלפון, מחיר
├── context/         # AuthContext (access token בזיכרון בלבד)
└── styles/
```

---

## 2. אפליקציות ושירותים חיצוניים

| שירות | שימוש | Tier | חלופה | הערות |
|---|---|---|---|---|
| **GitHub** | קוד, Issues, Actions, Dependabot, CodeQL, Secret Scanning | Free (ריפו ציבורי) | — | כל הסריקות חינמיות בריפו ציבורי |
| **Vercel** | אירוח Frontend + rewrite ל-API, Preview לכל PR | Hobby | Netlify, Cloudflare Pages | |
| **Render** | אירוח ה-API כ-Docker | Free web service | Azure App Service F1, Fly.io | נרדם אחרי ~15 דקות ללא תעבורה, התעוררות של עד כדקה |
| **Neon** | PostgreSQL מנוהל (Serverless) | Free (0.5GB) | Supabase, Render Postgres | Postgres נקי, האימות שלנו ב-.NET. Scale-to-zero אחרי כמה דקות, התעוררות בתוך שניות. Branching למסדי Preview. Render Postgres החינמי פג אחרי 30 יום, לכן לא נבחר |
| **Anthropic Claude API** | הזמנה בשפה טבעית, ניסוח הודעות | Pay-as-you-go | — | מודל קטן וזול (Haiku) לפענוח כוונה; תקרת הוצאה בחשבון |
| **Resend** | שליחת מיילים (אימות, איפוס סיסמה, הודעות קבוצה) | Free tier | SendGrid, Brevo | |
| **Twilio SMS** | SMS לשחקנים | Trial (שליחה רק למספרים מאומתים) | 019/Inforu (ספקים ישראלים) | בדמו: ספק מדומה |
| **WhatsApp** | (א) קישור `wa.me` לפתיחת צ'אט מוכן; (ב) WhatsApp Cloud API עם תבניות Utility | (א) חינם; (ב) תשלום לפי הודעה | Twilio WhatsApp | (ב) דורש אימות Meta Business, לכן ב-MVP רק (א) + ממשק מוכן ל-(ב) |
| **UptimeRobot / GitHub Actions cron** | Keep-alive ובדיקת זמינות | Free | — | |

**עיקרון:** כל ספק חיצוני ממומש מאחורי ממשק ב-Core, ונבחר בזמן ריצה לפי משתנה סביבה:

```csharp
public interface INotificationSender
{
    NotificationChannel Channel { get; }
    Task<SendResult> SendAsync(OutgoingNotification notification, CancellationToken ct);
}
// Providers: InAppSender, ResendEmailSender, TwilioSmsSender, WhatsAppCloudSender, SimulatedSender
```

---

## 3. מסד הנתונים

### 3.1 בחירה
**PostgreSQL** (מנוהל ב-Neon), דרך **EF Core 10 + Npgsql**, בגישת **Code-First** עם Migrations בלבד (אין שינויי סכמה ידניים).

**למה Postgres ולא SQL Server?** (1) שכבה חינמית אמיתית ב-Neon/Supabase. (2) תמיכה ב-`tstzrange` וב-**Exclusion Constraint**, שמאפשרים לאכוף "אין הזמנות חופפות" ברמת ה-DB. בדיקה רק בקוד (`if (!overlaps) insert`) פגיעה ל-Race Condition כששתי בקשות מגיעות במקביל; ה-Constraint מבטיח את BR-01 גם במקרה הזה.

### 3.2 דיאגרמת ישויות (ERD)

```
Users 1───* RefreshTokens
Users 1───* Teams (CoachUserId)
Users 0..1───1 Players (UserId, קישור אופציונלי)
Teams *───* Players  (דרך TeamMembers)
Courts 1───* Bookings
Teams 0..1───* Bookings
Users 1───* Bookings (BookedByUserId)
RecurringSeries 1───* Bookings
Bookings 1───* Payments
Teams 1───* TeamEvents ───0..1 Bookings
TeamEvents 1───* EventRsvps *───1 Players
Messages 1───* MessageRecipients *───1 Players
Users 1───* Messages (SenderUserId)
Users 1───* AuditLogs
Users 1───* AiUsageLogs
HallSettings (שורה אחת)
```

### 3.3 טבלאות

> סוגי מפתח: `Guid` (UUID v7 שנוצר באפליקציה, ממוין לפי זמן ולכן ידידותי לאינדקס). כל הזמנים `timestamptz` ב-UTC.

**Users**
| עמודה | טיפוס | הערות |
|---|---|---|
| Id | uuid PK | |
| FullName | varchar(100) | |
| Email | varchar(254) | Unique (case-insensitive, `citext` או נרמול ל-lowercase) |
| PhoneE164 | varchar(16) | פורמט E.164, למשל `+972501234567` |
| PasswordHash | varchar(200) | **Argon2id** (או BCrypt cost 12) |
| Role | smallint (enum) | Admin=1, Coach=2, Player=3 |
| IsActive | bool | |
| EmailVerifiedAt | timestamptz null | |
| FailedLoginCount / LockoutEndUtc | int / timestamptz null | נעילה אחרי 5 ניסיונות |
| CreatedAt / UpdatedAt / LastLoginAt | timestamptz | |

**RefreshTokens**: `Id, UserId FK, TokenHash (SHA-256), ExpiresAt, CreatedAt, RevokedAt null, ReplacedByTokenId null, CreatedByIp`. אינדקס Unique על `TokenHash`. **שומרים רק Hash**, כך שדליפת DB לא נותנת טוקנים שמישים.

**Courts**: `Id, Name, Description, HourlyRate numeric(10,2), PeakHourlyRate numeric(10,2) null, IsActive, SortOrder`.

**HallSettings** (שורה אחת): `TimeZone ('Asia/Jerusalem'), OpenTime, CloseTime, SlotMinutes (30), MinBookingMinutes (60), CancellationHours (24), RequiresApproval bool, PeakStart, PeakEnd`.

**Teams**: `Id, Name, CoachUserId FK→Users, AgeGroup varchar(30) null, Color varchar(7), IsActive, CreatedAt`. Unique על `Name`.

**Players**: `Id, FullName, PhoneE164, Email null, BirthDate date null, GuardianName null, GuardianPhoneE164 null, UserId FK null (Unique), ConsentMessaging bool, ConsentAt timestamptz null, CreatedAt`. אינדקס על `PhoneE164`.

**TeamMembers** (Many-to-Many): `TeamId FK, PlayerId FK, JerseyNumber smallint null, MemberRole (Player/Captain), JoinedAt`. PK מורכב `(TeamId, PlayerId)`. Unique חלקי `(TeamId, JerseyNumber) WHERE JerseyNumber IS NOT NULL`.

**RecurringSeries**: `Id, CourtId, TeamId null, DayOfWeek, LocalStartTime time, DurationMinutes, FromDate date, ToDate date, CreatedByUserId`.

**Bookings**
| עמודה | טיפוס | הערות |
|---|---|---|
| Id | uuid PK | |
| CourtId | uuid FK | |
| TeamId | uuid FK null | הזמנה פרטית בלי קבוצה אפשרית |
| BookedByUserId | uuid FK | |
| SeriesId | uuid FK null | |
| StartUtc / EndUtc | timestamptz | CHECK `EndUtc > StartUtc` |
| Status | smallint | Pending, Confirmed, Cancelled, Completed |
| Price | numeric(10,2) | מחושב בשרת בזמן יצירה (snapshot) |
| IsLateCancellation | bool | |
| Notes | varchar(500) null | |
| CreatedAt / UpdatedAt | timestamptz | |
| xmin | concurrency token | Optimistic Concurrency של Npgsql |

אילוצים ואינדקסים:
```sql
CREATE EXTENSION IF NOT EXISTS btree_gist;
ALTER TABLE "Bookings" ADD CONSTRAINT "EX_Bookings_NoOverlap"
  EXCLUDE USING gist ("CourtId" WITH =, tstzrange("StartUtc","EndUtc",'[)') WITH &&)
  WHERE ("Status" <> 3);  -- 3 = Cancelled
CREATE INDEX "IX_Bookings_Court_Start" ON "Bookings" ("CourtId","StartUtc");
CREATE INDEX "IX_Bookings_Team_Start"  ON "Bookings" ("TeamId","StartUtc");
```
ה-Constraint נכתב ב-Migration עם `migrationBuilder.Sql(...)`, כי EF לא ממדל Exclusion Constraints. ה-Repository תופס את שגיאת Postgres `23P01` וממיר אותה ל-`BookingConflictException`, שה-API מחזיר כ-`409 Conflict`. הטווח `[)` מאפשר הזמנה 20:00–21:00 ואחריה 21:00–22:00.

**Payments**: `Id, BookingId FK, Amount numeric(10,2), Method (Cash/Transfer/Bit/Card), PaidAt, RecordedByUserId, Reference varchar(100) null`.

> **הערות מימוש (S2):**
> - טבלת `Teams` נוצרה כבר ב-S2 (בלי סגל), כי הזמנה שייכת לקבוצה ו-BR-05 מגביל מאמן לקבוצות שלו. ניהול קבוצות ושחקנים מלא נשאר ל-S3.
> - ל-`Bookings` נוספו `CancellationReason varchar(300) null` ו-`CancelledAt timestamptz null`. כל ה-FK מ-`Bookings` ו-`Payments` הם `Restrict`: הזמנות הן רשומה חשבונאית, ולכן מגרש עם היסטוריה מושבת ולא נמחק (`409`).
> - תגובת `409` להתנגשות כוללת `conflicts` (טווחי זמן בלבד, בלי פרטים אישיים) ו-`alternatives`: אותה שעה במגרש אחר, או השעה הפנויה הקרובה באותו מגרש.
> - בדיקת החפיפה בקוד היא רק לנוחות (כדי להחזיר חלופות). מי שמכריע הוא ה-Constraint: שגיאת `23P01` מתורגמת ב-`UnitOfWork` ל-`BookingConflictException`, ושינוי מקביל של אותה שורה (`xmin`) ל-`409` של "השתנה על ידי מישהו אחר".
> - `GET /bookings/{id}` מחזיר `404` (לא `403`) להזמנה שאינה של המשתמש, כדי לא לאשר שמזהה קיים.
> - ביטול מאוחר (BR-07) נשאר לחיוב ומופיע בדוח החובות. ביטול של בקשה ממתינה לעולם אינו מאוחר.

> **הערות מימוש (חצי מגרש, 16.12):**
> - ל-`Bookings` ול-`RecurringSeries` נוספה עמודת `Area smallint` (‏0 = מגרש מלא, 1 = חצי א' (ימין), 2 = חצי ב' (שמאל)), עם `CHECK ("Area" IN (0,1,2))`. ל-`Courts` נוסף `AllowsHalfBooking bool` (מגרשים קטנים מוזמנים רק בשלמותם, אחרת `400`).
> - ה-Constraint הוחלף כך שכל הזמנה תופסת טווח של "יחידות מגרש": מלא = `[0,2)`, חצי א' = `[0,1)`, חצי ב' = `[1,2)`. שתי הזמנות מתנגשות רק אם גם הזמן וגם היחידות חופפים, כך ששני חצאים באותה שעה מותרים ומגרש מלא חוסם את שניהם:
>   `EXCLUDE USING gist ("CourtId" WITH =, tstzrange("StartUtc","EndUtc",'[)') WITH &&, int4range(CASE WHEN "Area"=2 THEN 1 ELSE 0 END, CASE WHEN "Area"=1 THEN 1 ELSE 2 END) WITH &&) WHERE ("Status" <> 3)`.
> - חצי מגרש עולה חצי מהמחיר. בהתנגשות, החלופה הראשונה היא החצי השני של אותו מגרש באותה שעה, אחריה מגרשים אחרים, ואחריה השעה הקרובה.
> - הזמינות (`GET /availability`) מחזירה לכל משבצת `isAvailable` (מלא), `halfAAvailable` ו-`halfBAvailable`. בטופס ההזמנה בוחרים חלק מהמגרש בלחיצה על תמונת המגרש, וחצאים תפוסים מוצגים באפור.

> **הערות מימוש (S3):**
> - טבלאות חדשות: `Players`, `TeamMembers` (מפתח מורכב `TeamId+PlayerId`, מספר חולצה ייחודי בקבוצה עם אינדקס חלקי ו-CHECK 0–99), `TeamEvents`, `EventRsvps`, `Messages`, `MessageRecipients` (ייחודי `MessageId+PlayerId+Channel`, אינדקס `(Status, NextAttemptAt)` ל-Outbox).
> - טלפונים נשמרים ב-E.164 אחרי נרמול בשרת (`PhoneNumbers.NormalizeIsraeli`); הלקוח מריץ את אותו כלל רק לחוויית משתמש. בדוח משלוח הטלפון ממוסך (`+97250***4567`).
> - עדכון פרטי שחקן: `PUT /teams/{teamId}/players/{playerId}` (בהקשר של קבוצה, כדי שבדיקת ההרשאה תהיה פשוטה: מאמן הקבוצה או מנהל). שינוי מספר חולצה/תפקיד: `PATCH .../membership`. מאמן אחר מקבל `404`.
> - Outbox: `POST /messages` מחזיר `202`. ה-`OutboxWorker` (BackgroundService) תופס עד 50 שורות עם `FOR UPDATE SKIP LOCKED` ו-lease של 2 דקות, כך ששני מופעים לא שולחים אותה שורה פעמיים. כישלון מתוזמן מחדש ב-`10s·2^attempts`, ואחרי 5 ניסיונות השורה `Failed`.
> - BR-06 נאכף בזמן השליחה: בלי הסכמה, שורות SMS/WhatsApp נכתבות כ-`Skipped` עם סיבה ולא נשלחות לעולם. בדמו SMS/WhatsApp/Email עוברים דרך `SimulatedNotificationSender` (סטטוסים אמיתיים, בלי הודעה אמיתית); InApp נמסר מיד לתיבת הדואר של השחקן.
> - הזמנה עם `createTeamEvent=true` יוצרת אימון מקושר (`TeamEvents.BookingId`), שמבוטל אוטומטית כשההזמנה מבוטלת או נדחית. RSVP אפשרי עד תחילת האירוע.
> - ייבוא CSV של סגל נדחה לשלב מאוחר יותר (לא נדרש לתרחיש הדמו).
> - תשלום שגדול מהיתרה נדחה (`400`). רישום תשלום מעדכן גם את ההזמנה, כך ש-`xmin` מונע מצב שבו שני מנהלים רושמים תשלום במקביל ועוברים את היתרה.

> **הערות מימוש (S4, AI):**
> - נקודות קצה (מאמן או מנהל בלבד, שחקן מקבל `403`): `POST /ai/booking/parse`, `POST /ai/messages/draft`, `GET /ai/quota`.
> - `parse` לא כותב הזמנה. הוא מחזיר הצעה (`BookingProposalDto`) עם `Preview` שמחושב ב-`BookingService.PreviewAsync`: אותן בדיקות של `POST /bookings` (שעות פתיחה, גריד, עבר, BR-05) ומחיר מהשרת, בלי לשמור. שגיאת ולידציה הופכת ל-`Issues`. ההזמנה נוצרת רק כשהמשתמש לוחץ "הזמנה" בטופס הרגיל (BR-08).
> - ספק: `ClaudeAiAssistant` (מודל `claude-haiku-5-5`, effort נמוך, כלי `propose_booking` עם `additionalProperties:false` ו-`anyOf` של enum מזהי המגרשים והקבוצות האמיתיים או `null` (ה-API דוחה `enum` לצד `type: ["string","null"]`); ניסוח הודעות ב-structured output). בלי מפתח (`Ai__AnthropicApiKey`) נבחר `RuleBasedAiAssistant`, מנתח כללים לעברית, כך שהדמו וה-CI עובדים בלי תלות חיצונית.
> - הקלט של המשתמש עובר כתוכן בלבד; ה-system prompt אומר במפורש להתעלם מהוראות בתוך הטקסט. גם אם המודל "משתכנע", הפלט עובר סניטציה (מזהה שלא ברשימה נמחק, משך 1–480 דקות, תאריך היום עד 180 יום קדימה) ואז את כל בדיקות השרת.
> - מכסה: 30 קריאות ליום לכל משתמש (לפי היום בשעון האולם), נרשמות ב-`AiUsageLogs (UserId, Feature, Provider, InputTokens, OutputTokens, Success, CreatedAt)` עם אינדקס `(UserId, CreatedAt)`. חריגה מחזירה `429` (`problems/ai-quota`), כשל של הספק או timeout של 15 שניות מחזירים `503` (`problems/ai-unavailable`). הלקוח מציג הודעה ומשאיר את הטופס הרגיל זמין.
> - הערכה: 30 משפטים בעברית ב-`booking-eval-he.json`, מורצים ב-`tools/Courtside.AiEval`. סף מעבר: 24/30. ספק הכללים מקבל 30/30, אבל נכתב מול אותם משפטים, ולכן המספר הזה מראה רק שהצנרת עובדת. הציון שקובע הוא הריצה מול Claude: **30/30** (16.12.2026, workflow ידני `ai-eval.yml` עם ה-secret `ANTHROPIC_API_KEY`, כ-42K טוקני קלט ו-10K פלט לכל הסט).

**TeamEvents**: `Id, TeamId FK, BookingId FK null, Type (Practice/Game/Other), Title, StartUtc, EndUtc, Location null, CreatedByUserId`. אינדקס `(TeamId, StartUtc)`.

**EventRsvps**: `EventId FK, PlayerId FK, Status (Going/NotGoing/Maybe), RespondedAt`. PK `(EventId, PlayerId)`.

**Messages**: `Id, SenderUserId FK, TeamId FK null, Subject null, Body varchar(2000), Channels (flags int), IsAiAssisted bool, CreatedAt`.

**MessageRecipients** (משמש גם כ-Outbox): `Id, MessageId FK, PlayerId FK, Channel, Destination (טלפון/מייל ברגע השליחה), Status (Queued/Sending/Sent/Delivered/Failed/Skipped), Attempts, NextAttemptAt, ProviderMessageId null, Error null, SentAt null`. אינדקס `(Status, NextAttemptAt)` עבור ה-Worker.

**AuditLogs**: `Id bigint identity, UserId null, Action varchar(60), EntityType, EntityId, OccurredAt, IpAddress, DetailsJson jsonb`. Append-only.

**AiUsageLogs**: `Id, UserId, Feature (NlBooking/MessageDraft), InputTokens, OutputTokens, Success, CreatedAt`. משמש לאכיפת מכסה יומית.

### 3.4 אילו נתונים נשמרים ואיך

| נתון | רגישות | איך נשמר | שמירה (Retention) |
|---|---|---|---|
| סיסמאות | קריטי | Argon2id hash בלבד, אף פעם לא טקסט גלוי, אף פעם לא בלוג | כל עוד החשבון קיים |
| Refresh Tokens | קריטי | SHA-256 hash; הטוקן עצמו רק בעוגייה HttpOnly | 7 ימים, רוטציה בכל שימוש |
| שם, טלפון, מייל של שחקנים | אישי (PII) | טקסט ב-DB, הצפנת דיסק ותעבורה של Neon (at rest + TLS); נגיש רק ל-Admin ולמאמן של הקבוצה | עד מחיקה; מחיקה = Hard delete + אנונימיזציה ב-MessageRecipients |
| פרטי קטינים / הורים | אישי רגיש | כמו PII, שדות אופציונליים בלבד | כנ"ל |
| הזמנות ותשלומים | עסקי | טבלאות רגילות | 7 שנים (חובת שמירת רשומות חשבונאיות) |
| תוכן הודעות | אישי | טקסט | 12 חודשים, אחר כך מחיקה אוטומטית ע"י Job |
| טקסט שנשלח ל-LLM | אישי | **לא נשמר**. נשמרים רק מונה טוקנים וסטטוס. לפני שליחה לא כוללים טלפונים, רק שמות מגרשים/קבוצות | — |
| Audit Log | אבטחה | Append-only | 12 חודשים |
| סודות (מפתחות API, JWT key, Connection string) | קריטי | **רק** במשתני סביבה של Render/Vercel ו-GitHub Secrets; `appsettings.json` בריפו בלי סודות | — |

גיבויים: GitHub Action שבועי (`.github/workflows/db-backup.yml`) מריץ `pg_dump`, מצפין ב-AES-256 ומעלה ל-Artifact שנשמר 56 יום. ה-repo ציבורי, ולכן ההצפנה היא שמגינה על הקובץ. בנוסף, תכנית Launch של Neon נותנת שחזור לנקודת זמן (PITR). שחזור: `docs/privacy/backup-and-restore.md`.

---

## 4. API

### 4.1 עקרונות
- REST תחת `/api/v1`, JSON, `camelCase`.
- Controllers דקים: מקבלים DTO, קוראים ל-Service, מחזירים תוצאה. אין לוגיקה ב-Controller.
- שגיאות בפורמט **RFC 9457 Problem Details** (`application/problem+json`), עם `traceId`.
- ולידציה: FluentValidation בשרת (מקור האמת) + Zod בלקוח (חוויית משתמש).
- Pagination: `?page=1&pageSize=20` (מקסימום 100), כותרת תשובה עם `totalCount`.
- תיעוד: OpenAPI + Swagger UI זמין ב-`/swagger` בסביבת הדמו (כדי שהבודקים יוכלו לנסות).
- Rate limiting מובנה של ASP.NET Core: Auth 5/דקה ל-IP, AI 10/דקה למשתמש, כללי 100/דקה למשתמש.

### 4.2 Endpoints

| Method | Path | תפקיד | תיאור |
|---|---|---|---|
| **Auth** ||||
| POST | `/auth/register` | Guest | הרשמה (ברירת מחדל Player; Coach באישור Admin) |
| POST | `/auth/login` | Guest | מחזיר access token בגוף התשובה + refresh בעוגייה |
| POST | `/auth/refresh` | Cookie | רוטציית refresh, access חדש |
| POST | `/auth/logout` | Auth | ביטול refresh token |
| POST | `/auth/forgot-password` / `/auth/reset-password` | Guest | איפוס בטוקן חד-פעמי במייל (תוקף 30 דקות) |
| GET | `/auth/me` | Auth | פרופיל המשתמש |
| **Users** ||||
| GET | `/users` | Admin | רשימה וחיפוש |
| PATCH | `/users/{id}/role` · `/users/{id}/status` | Admin | שינוי תפקיד / השבתה |
| **Courts & Settings** ||||
| GET | `/courts` | All | רשימת מגרשים |
| POST/PUT/DELETE | `/courts/{id?}` | Admin | ניהול מגרשים |
| GET/PUT | `/hall-settings` | All / Admin | שעות פעילות, מדיניות ביטול |
| **Availability & Bookings** ||||
| GET | `/availability?date=2026-12-08&courtId=` | All | משבצות פנויות (ללא פרטים אישיים) |
| GET | `/bookings?from=&to=&courtId=&teamId=` | Auth | Admin רואה הכול; Coach את שלו ואת של הקבוצות שלו; Player רק הזמנות פרטיות שלו |
| GET | `/bookings/{id}` | Auth (owner/admin) | |
| POST | `/bookings` | Auth | יצירה; `409` בהתנגשות. Player מזמין רק באופן פרטי, עד 5 הזמנות עתידיות |
| POST | `/bookings/preview` | Auth | מחיר וזמינות לפני אישור, בלי לשמור |
| POST | `/bookings/series` | Coach, Admin | סדרה קבועה; `dryRun=true` מחזיר התנגשויות בלי לשמור |
| PATCH | `/bookings/{id}` | owner/Admin | שינוי זמן/מגרש |
| POST | `/bookings/{id}/cancel` | owner/Admin | ביטול לפי מדיניות |
| POST | `/bookings/{id}/approve` · `/reject` | Admin | |
| POST | `/bookings/{id}/payments` | Admin | רישום תשלום |
| **Teams & Players** ||||
| GET/POST | `/teams` | Coach, Admin | |
| GET/PUT/DELETE | `/teams/{id}` | coach-owner/Admin | |
| GET/POST | `/teams/{id}/players` | coach-owner/Admin | רשימה / הוספת שחקן |
| POST | `/teams/{id}/players/import` | coach-owner/Admin | ייבוא CSV (עד 100 שורות, ולידציה לכל שורה) |
| PUT/DELETE | `/players/{id}` | coach-owner/Admin | |
| DELETE | `/teams/{id}/players/{playerId}` | coach-owner/Admin | הוצאה מהקבוצה |
| **Calendar & RSVP** ||||
| GET | `/calendar?from=&to=&view=hall\|team&teamId=` | Auth | אירועים מאוחדים ליומן |
| POST/PUT/DELETE | `/teams/{id}/events/{eventId?}` | coach-owner/Admin | |
| PUT | `/events/{id}/rsvp` | Player (חבר קבוצה) | Going/NotGoing/Maybe |
| GET | `/events/{id}/rsvps` | coach-owner/Admin | |
| GET | `/calendar/team/{id}.ics?token=` | טוקן קריאה | ייצוא ICS (מחוץ ל-MVP) |
| **Messaging** ||||
| POST | `/messages` | Coach, Admin | `{ teamId \| playerIds[], body, channels[] }`, מחזיר `202 Accepted` |
| GET | `/messages?teamId=` | Coach, Admin | היסטוריה |
| GET | `/messages/{id}/recipients` | Coach, Admin | סטטוס לכל נמען |
| GET | `/me/inbox` | Player | הודעות באפליקציה |
| POST | `/webhooks/twilio/status` | חתימת Twilio | עדכון סטטוס מסירה (אימות `X-Twilio-Signature`) |
| **AI** ||||
| POST | `/ai/booking/parse` | Coach, Admin | טקסט חופשי → הצעת הזמנה מובנית (לא שומר!) |
| POST | `/ai/messages/draft` | Coach, Admin | נושא + טון → טיוטת הודעה |
| **Reports** ||||
| GET | `/reports/utilization?from=&to=` | Admin | ניצולת לפי מגרש/שעה |
| GET | `/reports/outstanding-payments` | Admin | חובות פתוחים |
| **Ops** ||||
| GET | `/health` | Public | בדיקת חיות + DB (משמש keep-alive) |

### 4.3 דוגמה: יצירת הזמנה
```http
POST /api/v1/bookings
Authorization: Bearer <access>
{ "courtId": "0193…", "teamId": "0193…", "startLocal": "2026-12-08T20:00", "durationMinutes": 120, "notes": "אימון" }
```
```http
201 Created
{ "id": "0193…", "status": "Confirmed", "startUtc": "2026-12-08T18:00:00Z", "endUtc": "2026-12-08T20:00:00Z", "price": 360.00 }
```
התנגשות: `409 Conflict` עם `{"type":"…/booking-conflict","title":"המגרש תפוס בשעות שנבחרו","conflicts":[…]}`.

### 4.4 רכיב ה-LLM (Claude)

**הזמנה בשפה טבעית** (`/ai/booking/parse`):
1. השרת בונה Prompt עם הקשר מינימלי: התאריך של היום ב-Asia/Jerusalem, רשימת מגרשים (שם+Id), הקבוצות של המאמן (שם+Id), שעות פעילות.
2. קריאה ל-Claude עם **Tool Use** וכלי יחיד `propose_booking` עם JSON Schema קשיח (`courtId`, `teamId`, `date`, `startTime`, `durationMinutes`, `confidence`, `clarificationQuestion`). המודל חייב להחזיר מבנה, לא טקסט חופשי.
3. השרת **מוודא** את הפלט: Ids קיימים ושייכים למשתמש, זמן חוקי לפי BR-02/03, ובודק זמינות.
4. מוחזרת *הצעה* ל-UI. רק לחיצה על "אשר" קוראת ל-`POST /bookings` הרגיל (BR-08). כך ה-LLM אף פעם לא כותב ל-DB.

**ניסוח הודעות** (`/ai/messages/draft`): מקבל כוונה ("האימון ביום חמישי עובר ל-21:00", טון: רשמי/חברי) ומחזיר טיוטה בעברית עד 500 תווים. המשתמש עורך ושולח.

**הגנות:** תוכן המשתמש מועבר כ-user content בלבד (לא בתוך ה-system prompt); הפלט עובר ולידציה בשרת ולא מבוצע כקוד; מכסה של 30 בקשות AI למשתמש ליום (`AiUsageLogs`); timeout של 15 שניות; אם ה-API לא זמין, ה-UI חוזר לטופס הרגיל.

### 4.5 שליחת הודעות (Outbox)
`POST /messages` שומר `Message` + שורת `MessageRecipient` לכל נמען וערוץ (סטטוס `Queued`) **באותה טרנזקציה**, ומחזיר `202`. `BackgroundService` שולף שורות `Queued` (`FOR UPDATE SKIP LOCKED`), שולח דרך ה-`INotificationSender` המתאים, ומעדכן סטטוס. כשל = Retry עם Exponential Backoff (עד 5 ניסיונות). למה? שליחה ל-15 שחקנים ב-SMS לא תתקע את בקשת ה-HTTP, ושום הודעה לא הולכת לאיבוד אם השרת נופל באמצע.

---

## 5. אבטחת מידע

### 5.1 אימות והרשאות
- **סיסמאות:** Argon2id (`Konscious.Security.Cryptography` או `Isopoh.Cryptography.Argon2`), פרמטרים: 64MB זיכרון, 3 איטרציות. מדיניות: לפחות 10 תווים, בדיקה מול רשימת סיסמאות נפוצות.
- **JWT Access Token:** תוקף 15 דקות, חתימת HS256 עם מפתח של 256 ביט ממשתנה סביבה, Claims: `sub`, `role`, `jti`. מוחזק **בזיכרון** בצד הלקוח (לא ב-localStorage), כדי שחולשת XSS לא תוכל לגנוב אותו מהאחסון.
- **Refresh Token:** אקראי 256 ביט, בעוגיית `HttpOnly; Secure; SameSite=Strict; Path=/api/v1/auth`, רוטציה בכל שימוש וזיהוי שימוש חוזר (Reuse detection: שימוש בטוקן שכבר הוחלף מבטל את כל השרשרת).
- **הרשאות:** `[Authorize(Roles=…)]` לבדיקת תפקיד, ו-**Resource-based authorization** (`IAuthorizationService` + Handlers כמו `TeamOwnerHandler`) כדי שמאמן לא יגיע לקבוצה של מאמן אחר דרך שינוי Id ב-URL (הגנה מ-IDOR).
- **נעילת חשבון:** 5 ניסיונות כושלים → נעילה ל-15 דקות; הודעת שגיאה אחידה ("פרטים שגויים") שלא מגלה אם המייל קיים.

### 5.2 הגנה מפני חולשות נפוצות (OWASP Top 10)

| איום | הגנה |
|---|---|
| SQL Injection | EF Core/LINQ בלבד, שאילתות פרמטריות. `FromSqlRaw` אסור; אם צריך, רק `FromSqlInterpolated` |
| XSS | React מבצע escape כברירת מחדל; איסור על `dangerouslySetInnerHTML`; תוכן הודעות מוצג כטקסט; כותרת CSP קשוחה ב-Vercel (`default-src 'self'`) |
| CSRF | Access token ב-Header (לא עוגייה) מנטרל CSRF ברוב ה-API. Refresh בעוגייה `SameSite=Strict` + בדיקת `Origin` ב-`/auth/refresh` |
| IDOR / Broken Access Control | בדיקת בעלות בכל endpoint ב-Service; בדיקות אינטגרציה ייעודיות ("Coach A לא יכול לקרוא את Team B") |
| Mass Assignment | DTOs ייעודיים לכל פעולה, אף פעם לא Entity ישירות מה-Body |
| Brute force / DoS | Rate Limiting, נעילת חשבון, הגבלת גודל Body (1MB) |
| Prompt Injection | ה-LLM מחזיר רק Tool call מובנה, השרת מאמת כל שדה, ואין למודל כלים עם יכולת כתיבה |
| Secrets leakage | משתני סביבה, GitHub Secret Scanning + Push Protection, `.gitignore` ל-`appsettings.*.local.json` ו-`.env` |
| Webhook spoofing | אימות חתימה (Twilio `X-Twilio-Signature`, Meta `X-Hub-Signature-256`) |
| גישה ישירה ל-DB | ה-DB נגיש רק דרך Connection string עם TLS שנמצא במשתני הסביבה של Render. משתמש DB ייעודי לאפליקציה בלי הרשאות Owner/Superuser; משתמש נפרד להרצת Migrations |

### 5.3 רשת ותשתית
- HTTPS בכל מקום: Vercel ו-Render מספקים TLS; `UseHttpsRedirection` + `UseHsts` (max-age שנה). חיבור DB עם `SSL Mode=Require`.
- CORS: רשימה סגורה מתוך `Cors:AllowedOrigins` (דומיין Vercel + `http://localhost:5173`), בלי `AllowAnyOrigin`, עם `AllowCredentials`.
- Security Headers (גם ב-API וגם ב-`vercel.json`): `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `X-Frame-Options: DENY`, `Permissions-Policy`.
- ולידציה בשני הצדדים: Zod בלקוח, FluentValidation בשרת. טלפון בפורמט E.164 (`libphonenumber-csharp` בשרת, `libphonenumber-js` בלקוח).
- לוגים מובנים (Serilog) **בלי** סיסמאות, טוקנים או גוף בקשות Auth; מספרי טלפון מוסתרים חלקית בלוג (`+97250***4567`).
- קונטיינר: תמונת `mcr.microsoft.com/dotnet/aspnet:10.0` (או chiseled), ריצה כמשתמש לא-root.

### 5.4 תזמון סריקות אבטחה

| כלי | מה סורק | מתי | פעולה בממצא |
|---|---|---|---|
| **Dependabot version updates** | NuGet, npm, GitHub Actions, Docker base image | כל יום שני 06:00 (Asia/Jerusalem) | PR אוטומטי; מיזוג אחרי CI ירוק |
| **Dependabot security alerts** | חולשות ידועות (GitHub Advisory DB) | רציף (בכל פרסום advisory) | High/Critical: תיקון תוך 48 שעות |
| **CodeQL** (`csharp`, `javascript-typescript`) | חולשות בקוד (SAST) | בכל Push ל-`main`, בכל PR, ופעם בשבוע (ראשון 03:00) | חוסם מיזוג PR עם ממצא High |
| **Secret Scanning + Push Protection** | סודות שנדחפו לריפו | רציף; חוסם Push עם סוד | החלפת הסוד מיד (Rotate) |
| **Dependency Review Action** | תלויות חדשות פגיעות ב-PR | בכל PR | חוסם PR עם תלות High |
| **`dotnet list package --vulnerable`** + **`npm audit --audit-level=high`** | תלויות | בכל ריצת CI | נכשל ב-High |
| **Trivy** | תמונת Docker של ה-API | בכל Build של התמונה + שבועי | נכשל ב-Critical |
| **OWASP ZAP Baseline** | סריקה דינמית (DAST) של אתר הדמו החי | שבועי (ראשון 04:00) + ידני לפני הגשה | Issue אוטומטי בריפו |
| **בדיקת הרשאות DB** | הרשאות משתמשי Neon, Roles, חיבורים לא מוצפנים | חודשי + אחרי כל Migration | תיקון ב-Migration הבא |
| **OpenSSF Scorecard** | היגיינת ריפו (Branch protection, Pinned actions) | שבועי | שיפור הדרגתי |
| **סקירה ידנית** | בדיקת הרשאות ו-IDOR מול רשימת ה-endpoints | לפני כל Milestone ולפני הגשה | |

> **הערות מימוש (S5):**
> - `trivy.yml`: בונה את תמונת ה-API וסורק אותה בכל שינוי ב-`backend/` ופעם בשבוע (ראשון 04:00). כל הממצאים עולים ללשונית Security כ-SARIF, וה-Job נכשל רק על Critical שיש לו תיקון. ה-Action מוצמד ל-SHA של v0.36.0, גרסה שפורסמה אחרי אירוע חטיפת התגים של מרץ 2026 (GHSA-69fq-xp46-6x23).
> - `zap-baseline.yml`: סריקה פסיבית של אתר הדמו החי (בלי payloads של התקפה), שבועית וידנית, עם Issue אוטומטי לממצאים. חוקים שהוחרגו נמצאים ב-`.zap/rules.tsv` עם נימוק.
> - סריקה מקומית לפני ההגשה (`trivy fs` על כל הריפו: תלויות NuGet ו-npm, סודות, Dockerfiles): אפס חולשות ואפס סודות. ממצא אחד תוקן: `frontend/Dockerfile.dev` רץ כ-root ועכשיו רץ כמשתמש `node`.
> - בדיקה ידנית של עוגיית ה-refresh: `HttpOnly; Secure; SameSite=Strict; Path=/api/v1/auth`.
> - הגופנים (Heebo ו-Rubik) נארזים עכשיו עם האתר (`@fontsource-variable`) במקום Google Fonts. כך ה-CSP מאפשר גופנים וסגנונות רק מ-`'self'`, ה-IP של המבקר לא נשלח לצד שלישי, ובוטל משאב שחסם את הרינדור.
> - Lighthouse במובייל על Build של ייצור: ביצועים 91–93, נגישות 100, Best Practices 100, SEO 100. מה ששיפר: גופנים מקומיים, טעינה עצמאית (lazy) לכל דף שמאחורי התחברות, `robots.txt`, ובלי קריאת refresh מיותרת למבקר חדש (דגל `cs_session_hint` ב-localStorage, בלי טוקן ובלי מידע אישי).
> - ריצת ZAP הראשונה על האתר החי (15.12.2026) לא מצאה שום ממצא בדרגת High או Medium. מה שטופל: `style-src` בלי `'unsafe-inline'` בכל האפליקציה (React מגדיר צבעי קבוצה דרך CSSOM, ולכן אין צורך בו; Swagger נשאר עם המדיניות הקודמת), `object-src 'none'`, כותרות `Cross-Origin-Opener-Policy`, `Cross-Origin-Resource-Policy` ו-`Cross-Origin-Embedder-Policy`, ו-`Access-Control-Allow-Origin` שמוגבל לדומיין של האתר במקום `*`. ממצאים אינפורמטיביים או false positive הוחרגו ב-`.zap/rules.tsv`, ולכל אחד מהם יש נימוק.
> - `demo-reset.yml` (איפוס לילי של הדמו) נדחה: ה-Seed רץ בעליית ה-API ומשלים רק נתונים חסרים, וזה מספיק לבדיקה.

הגנות ריפו: Branch protection על `main` (PR חובה, CI ירוק, CodeQL ירוק), Actions מוצמדים ל-SHA, `permissions: read-all` כברירת מחדל ב-workflows, קובץ `SECURITY.md` עם דרך לדיווח חולשות.

---

## 6. סביבות ופריסה

| סביבה | Frontend | API | DB |
|---|---|---|---|
| Local | `npm run dev` (Vite, 5173) | `dotnet run` או `docker compose up` | Postgres בקונטיינר |
| Preview | Vercel Preview לכל PR | API של הדמו | Neon (branch לדמו) |
| Demo/Prod | Vercel Production | Render (Docker, Deploy מ-`main`) | Neon |

CI/CD (GitHub Actions):
1. `ci.yml`: Build + Test לשרת (`dotnet test`) ולקוח (`tsc --noEmit`, `eslint`, `vitest`), בדיקות אינטגרציה מול Postgres בקונטיינר (Testcontainers).
2. `codeql.yml`, `dependency-review.yml`, `zap-baseline.yml`, `trivy.yml`.
3. Deploy: Vercel ו-Render מחוברים ל-GitHub ומפרסמים אוטומטית מ-`main`. Migrations רצות בעליית ה-API (`Database.MigrateAsync()` בדמו) או כ-step נפרד ב-CI (עדיף בייצור).
4. `keepalive.yml`: cron שבועי שקורא ל-`/api/v1/health` כדי לוודא שה-API וה-DB זמינים.
5. `demo-reset.yml`: cron לילי שמאפס את נתוני הדמו ל-Seed (דרך endpoint מוגן ב-secret או פקודת CLI), כך שבודקים תמיד מקבלים מצב נקי.

## 7. ביצועים וזמינות (NFR טכניים)
- p95 של `GET /calendar` לשבוע: פחות מ-300ms (בלי cold start), בזכות האינדקסים `(CourtId, StartUtc)`.
- `AsNoTracking()` ו-Projection ל-DTO בכל שאילתות הקריאה.
- Lighthouse Mobile מעל 90 (Performance, Accessibility).
- נגישות: WCAG 2.1 AA (ניגודיות, ניווט מקלדת, `aria-*` ביומן ובמודאלים).
