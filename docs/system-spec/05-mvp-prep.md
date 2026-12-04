# 05 · מסמך הכנה ל-MVP — Courtside

## 1. הגדרת ה-MVP
**הגרסה הקטנה ביותר שמוכיחה את ערך המוצר ועומדת בכל דרישות הקורס:**
מאמן נכנס, רואה יומן מגרשים, מזמין מגרש (ידנית או בשפה טבעית), מעדכן את הקבוצה בהודעה, והשחקנים מאשרים הגעה. מנהל האולם רואה הכול ורושם תשלומים.

כל סיפורי ה-**M** ב-[04-prd.md](04-prd.md) נכנסים. סיפורי **S** נכנסים רק אם נשאר זמן, לפי הסדר: B6, D4, A3, C3, E4, B8.

## 2. מה בכוונה לא נכנס (ולמה)
| נושא | למה לא עכשיו |
|---|---|
| SMS/WhatsApp אמיתיים | דורשים אימות עסקי ועולים כסף. במקום זה: ספק `Simulated` עם מסך "Outbox", וקישורי `wa.me`. הממשק `INotificationSender` מוכן לספק אמיתי |
| סליקה | מורכבות רגולטורית; מעקב תשלומים ידני מספיק להוכחת ערך |
| Multi-tenant | אולם אחד מספיק להדגמה; `HallSettings` כבר מבודד את הקונפיגורציה |

## 3. מבנה הריפו

```
courtside-hall-manager/
├── README.md                      # קישור לדמו, משתמשי דמו, הרצה מקומית, צילומי מסך
├── SECURITY.md
├── LICENSE                        # MIT
├── docker-compose.yml             # postgres + api + frontend לפיתוח מקומי
├── .github/
│   ├── dependabot.yml
│   └── workflows/ ci.yml · codeql.yml · dependency-review.yml · trivy.yml · zap-baseline.yml · keepalive.yml · demo-reset.yml
├── docs/
│   └── system-spec/
│       ├── README.md
│       ├── 01-business-plan.md
│       ├── 02-business-spec-and-kickoff.md
│       ├── 03-design-level-spec.md
│       ├── 04-prd.md
│       └── 05-mvp-prep.md
├── backend/
│   ├── Courtside.sln
│   ├── Dockerfile
│   ├── src/
│   │   ├── Courtside.Core/        # Entities, Enums, Interfaces, DTOs, Exceptions
│   │   ├── Courtside.Data/        # DbContext, Configurations, Migrations, Repositories, Seed
│   │   ├── Courtside.Services/    # Business logic, Validators, External providers
│   │   └── Courtside.Api/         # Controllers, Auth, Middleware, Program.cs
│   └── tests/
│       ├── Courtside.Services.Tests/      # xUnit + NSubstitute
│       └── Courtside.Api.IntegrationTests/ # WebApplicationFactory + Testcontainers (Postgres)
└── frontend/
    ├── vercel.json                # rewrites /api/* → Render, security headers
    ├── package.json
    ├── tsconfig.json              # strict
    └── src/ components · pages · services · hooks · models · schemas · utils · context
```

## 4. חשבונות והגדרות נדרשות (Checklist לפני פיתוח)

| # | פעולה | מי | סטטוס |
|---|---|---|---|
| 1 | חיבור GitHub ל-Claude ויצירת ריפו ציבורי `courtside-hall-manager` | Eden מאשר | ☐ |
| 2 | הפעלת Dependabot alerts, Secret scanning, Push protection, Branch protection על `main` | Claude (בהרשאת Eden) | ☐ |
| 3 | פרויקט Supabase חדש (Region: Frankfurt, הקרוב לישראל), משתמש DB ייעודי לאפליקציה | Claude דרך ה-connector / Eden | ☐ |
| 4 | פרויקט Vercel מחובר לריפו, Root: `frontend` | Claude דרך ה-connector | ☐ |
| 5 | Web Service ב-Render מסוג Docker, Root: `backend` | Eden (אין connector) | ☐ |
| 6 | מפתח Anthropic API + תקרת הוצאה חודשית (למשל 10$) | Eden | ☐ |
| 7 | חשבון Resend (דומיין שליחה או כתובת הבדיקה של Resend) | Eden | ☐ |
| 8 | (אופציונלי) Twilio trial | Eden | ☐ |

### משתני סביבה

| משתנה | איפה | דוגמה / הערה |
|---|---|---|
| `ConnectionStrings__Default` | Render | Connection string של Supabase (Session pooler, `SSL Mode=Require`) |
| `Jwt__SigningKey` | Render | 32+ בתים אקראיים (`openssl rand -base64 48`) |
| `Jwt__Issuer` / `Jwt__Audience` | Render | `courtside-api` / `courtside-web` |
| `Cors__AllowedOrigins__0` | Render | `https://courtside-hall-manager.vercel.app` |
| `Anthropic__ApiKey` / `Anthropic__Model` | Render | מודל Haiku העדכני |
| `Ai__DailyQuotaPerUser` | Render | `30` |
| `Email__Provider` / `Resend__ApiKey` | Render | `Resend` או `Simulated` |
| `Sms__Provider` | Render | `Simulated` בדמו |
| `Demo__Enabled` / `Demo__ResetSecret` | Render | הפעלת Seed ו-endpoint איפוס |
| `VITE_API_BASE` | Vercel | `/api/v1` (בזכות ה-rewrite) |

אף ערך מכאן לא נכנס לריפו. בריפו יהיה `appsettings.Example.json` ו-`.env.example` עם placeholders בלבד.

## 5. נתוני דמו (Seed) ומשתמשים לבודקים

נתונים מומצאים לחלוטין (מספרי טלפון מהטווח הפיקטיבי `+972-50-000-XXXX`):
- אולם "Courtside Demo Arena", 3 מגרשים (מגרש 1 מלא, מגרש 2 מלא, מגרש 3 חצי).
- 3 קבוצות: "הפועל נוער U16", "ותיקים שלישי", "ליגת חברים", עם 10–14 שחקנים בכל אחת.
- הזמנות לשבועיים קדימה, כולל סדרה שבועית אחת, תשלומים חלקיים, אירועים עם RSVP, והודעות היסטוריות.

| תפקיד | מייל | סיסמה |
|---|---|---|
| Admin | `admin@courtside.demo` | `Demo!Admin2026` |
| Coach | `coach@courtside.demo` | `Demo!Coach2026` |
| Player | `player@courtside.demo` | `Demo!Player2026` |

הסיסמאות האלה ציבוריות בכוונה ושייכות לחשבונות דמו בלבד. ה-Seed רץ רק כש-`Demo__Enabled=true`, ו-Workflow לילי מאפס את הנתונים.
בעמוד הכניסה יהיו כפתורי "כניסה מהירה כ-Admin/Coach/Player" כדי שבודק לא יצטרך להקליד.

## 6. תכנית עבודה (ספרינטים של שבוע)

| ספרינט | תוצרים | הגדרת סיום |
|---|---|---|
| **S0 · תשתית** | Solution + 4 פרויקטים, Vite app, docker-compose, CI ירוק, CodeQL + Dependabot, פריסה ריקה (Hello) ל-Vercel ו-Render, Supabase מחובר, `/health` | קישור חי מחזיר `200` |
| **S1 · Auth + מגרשים** | ישויות User/RefreshToken/Court/HallSettings, Migration ראשון, Register/Login/Refresh/Logout, הרשאות לפי תפקיד, ניהול מגרשים, מסכי כניסה והגדרות | בדיקות אינטגרציה ל-Auth עוברות |
| **S2 · הזמנות + יומן** | Booking + Exclusion Constraint, Availability, יצירה/ביטול/סדרה, יומן אולם בנייד ובדסקטופ, תשלומים | בדיקת מקביליות: 2 הזמנות חופפות במקביל, אחת נכשלת ב-409 |
| **S3 · קבוצות + תקשורת** | Teams/Players/TeamMembers, סגל, `tel:` ו-`wa.me`, Messages + Outbox Worker, Inbox, TeamEvents + RSVP | הודעה לקבוצה מופיעה ב-Inbox של השחקן ובמסך הסטטוסים |
| **S4 · AI** | `/ai/booking/parse` עם Tool Use, `/ai/messages/draft`, מכסות, UI של שדה AI, סט בדיקות של 30 משפטים בעברית | 80% הצלחה על הסט |
| **S5 · ליטוש והגשה** | Seed מלא, כניסה מהירה, ZAP + Trivy, תיקון ממצאים, Lighthouse, README עם צילומי מסך + GIF, סרטון דמו קצר, עדכון האפיון | כל הקריטריונים בסעיף 8 מתקיימים |

## 7. Definition of Done (לכל משימה)
- קוד עובר Build, Lint ו-Format בשני הצדדים.
- בדיקות יחידה ללוגיקה חדשה ב-Services; בדיקת אינטגרציה לכל endpoint חדש, כולל מקרה הרשאה שלילי.
- ולידציה בלקוח ובשרת.
- אין סודות בקוד; משתנה סביבה חדש מתועד ב-`.env.example`.
- Migration חדש נבדק מקומית ונכלל ב-PR.
- המסך נבדק ברוחב 375px וב-1280px.
- CodeQL ו-Dependency Review ירוקים.

## 8. צ'קליסט הגשה (מה הבודק יראה)
- [ ] ריפו ציבורי עם README ברור (עברית + אנגלית בקצרה)
- [ ] קישור דמו חי: `https://courtside-hall-manager.vercel.app` (שם סופי לפי זמינות ב-Vercel)
- [ ] Swagger UI ציבורי לדמו
- [ ] 3 משתמשי דמו + כניסה מהירה
- [ ] `docker compose up` מריץ את כל המערכת מקומית
- [ ] Badges של CI, CodeQL ו-License ב-README
- [ ] תיקיית `docs/system-spec` מעודכנת
- [ ] הסבר על ה-Cold start של Render ב-README

## 9. תרחיש דמו לבודק (5 דקות)
1. פתח את הקישור. אם מופיע "מעיר את השרת", המתן עד דקה.
2. "כניסה מהירה כ-Coach".
3. ביומן, הקלד בשדה ה-AI: *"תזמין את מגרש 2 ביום שלישי הבא ב-20:00 לשעתיים להפועל נוער"*. בדוק את ההצעה ואשר.
4. נסה להזמין את אותה משבצת שוב, וראה הודעת התנגשות עם הצעה חלופית.
5. היכנס לקבוצה, לחץ "נסח עם AI", ושלוח לכל הקבוצה. צפה בסטטוסים.
6. צא, היכנס כ-Player, ראה את ההודעה ב-Inbox, ואשר הגעה לאירוע.
7. היכנס כ-Admin: ראה את ההזמנה החדשה, רשום תשלום, וצפה בדוח חובות.

## 10. סיכונים ל-MVP
| סיכון | צמצום |
|---|---|
| זמן פיתוח היומן ב-RTL | FullCalendar עם `direction: 'rtl'`; תצוגת רשימה כברירת מחדל בנייד |
| תאריכים ואזורי זמן | כל ההמרות ב-Service אחד (`IClock` + `TimeZoneInfo` של Asia/Jerusalem), עם בדיקות יחידה למעבר שעון קיץ/חורף |
| Exclusion Constraint ב-EF | Migration ידני עם `Sql()`, ובדיקת אינטגרציה מול Postgres אמיתי (לא InMemory, שלא תומך בזה) |
| פענוח AI שגוי | אישור מפורש לפני שמירה + שאלת הבהרה + fallback לטופס |
