# אפיון מערכת — Courtside

מערכת לניהול אולם כדורסל: השכרת מגרשים, ניהול קבוצות ושחקנים, יומן, RSVP ותקשורת עם שחקנים, עם עוזר AI בעברית.

| # | מסמך | תוכן |
|---|---|---|
| 01 | [תכנית עסקית](01-business-plan.md) | בעיה, פתרון, שוק, מתחרים, מודל הכנסות, עלויות, SWOT, רגולציה |
| 02 | [אפיון עסקי ומסמך התנעה](02-business-spec-and-kickoff.md) | מטרת המערכת, תפקידים, תהליכים, כללים עסקיים, היקף, סיכונים, אבני דרך |
| 03 | [אפיון Design Level](03-design-level-spec.md) | ארכיטקטורה, שירותים חיצוניים, סכמת DB, אילו נתונים נשמרים ואיך, API, רכיב LLM, אבטחה ותזמון סריקות |
| 04 | [PRD](04-prd.md) | פרסונות, User Stories וקריטריוני קבלה, NFR, מסכים, מדדים |
| 05 | [הכנה ל-MVP](05-mvp-prep.md) | היקף MVP, מבנה ריפו, חשבונות ומשתני סביבה, Seed ומשתמשי דמו, ספרינטים, צ'קליסט הגשה |

**Stack בקצרה:** ASP.NET Core 10 (Clean Architecture) · EF Core Code-First · PostgreSQL (Supabase) · React + TypeScript strict (Vite) · JWT + Argon2id · Claude API · Vercel + Render · GitHub Actions, CodeQL, Dependabot.
