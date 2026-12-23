# גיבוי ושחזור

## מה רץ
`.github/workflows/db-backup.yml` רץ כל יום ראשון ב-01:30 UTC (ואפשר להריץ ידנית: Actions → Weekly DB backup → Run workflow). הוא קורא ל-`tools/backup/db-backup.sh`, ש:
1. מריץ `pg_dump` בפורמט custom (דחוס) מתוך קונטיינר `postgres:18-alpine`, כך שהלקוח תמיד חדש מגרסת השרת של Neon.
2. מצפין את הקובץ ב-gpg עם AES-256 והסיסמה `BACKUP_PASSPHRASE`. הסיסמה עוברת דרך file descriptor, לא בשורת הפקודה.
3. מפענח עותק זמני ומריץ `pg_restore --list` כדי לוודא שהגיבוי באמת ניתן לשחזור. אם אין בו נתוני טבלאות, הריצה נכשלת.
4. מעלה `courtside-<זמן>.dump.gpg` וקובץ `sha256` כ-Artifact שנשמר 56 יום (שמונה גיבויים).

ה-repo ציבורי, וכל משתמש GitHub מחובר יכול להוריד Artifacts. לכן הקובץ מוצפן, וללא הסיסמה הוא חסר ערך.

## הגדרה חד-פעמית (בעל המאגר)
ב-GitHub: Settings → Secrets and variables → Actions → New repository secret:

| Secret | ערך |
|---|---|
| `NEW_DATABASE_URL` | ה-connection string של Neon: URI (`postgresql://...`) או הצורה של .NET (`Host=...;Database=...`) שה-API משתמש בה. כתובת `-pooler` מוחלפת אוטומטית בחיבור הישיר, ש-pg_dump צריך |
| `BACKUP_PASSPHRASE` | סיסמה אקראית של 32+ תווים (למשל `openssl rand -base64 32`). **לשמור גם במנהל סיסמאות**: בלי הסיסמה אי אפשר לשחזר, ו-GitHub לא מציג secret אחרי שנשמר |

עד שה-secrets מוגדרים, הריצה השבועית נכשלת עם הודעה ברורה. זה בכוונה: גיבוי שלא קורה בשקט גרוע מריצה אדומה.

## שחזור
1. מורידים את ה-Artifact מעמוד הריצה ב-Actions ופורסים את ה-zip.
2. בודקים שלמות: `sha256sum -c courtside-*.dump.gpg.sha256`
3. מפענחים:
   ```bash
   gpg --decrypt --output courtside.dump courtside-<זמן>.dump.gpg   # מבקש את הסיסמה
   ```
4. משחזרים ל-DB **חדש** (לא דורסים את הייצור לפני שבדקתם): ב-Neon יוצרים branch או DB ריק, ואז:
   ```bash
   pg_restore --no-owner --no-privileges --exit-on-error -d "postgresql://...new-db...?sslmode=require" courtside.dump
   ```
5. בודקים: `select count(*) from "Users";`, מתחברים לאפליקציה מול ה-DB החדש (משנים זמנית את `ConnectionStrings__Default` ב-Render).
6. כשהכול תקין, מחליפים את ה-connection string של הייצור ל-DB המשוחזר, ומוחקים את `courtside.dump` המפוענח מהמחשב.

הטריגר שמגן על יומן הביקורת משוחזר יחד עם הסכמה, כך שגם אחרי שחזור היומן נשאר append-only.

### חלופה מהירה: PITR של Neon
לתקלה מ-6 השעות האחרונות (חלון השחזור בתוכנית החינמית של Neon) (מחיקה בטעות, migration שבור), Neon מאפשר לשחזר branch לנקודת זמן מתוך הקונסולה (Restore). זה מהיר יותר מ-pg_dump; הגיבוי השבועי הוא הרשת למקרה ש-Neon עצמו או החשבון נפגעים.

## תרגול
פעם בחצי שנה משחזרים גיבוי אמיתי ל-branch זמני ב-Neon לפי השלבים למעלה, ורושמים כאן.

| תאריך | גיבוי | תוצאה |
|---|---|---|
| 22.12.2026 | גיבוי של DB מקומי (סקריפט זהה) | שוחזר ל-DB ריק: 20 טבלאות עם נתונים, הטריגר של יומן הביקורת קיים. הגיבוי בייצור ייבדק בריצה הראשונה אחרי שיוגדרו ה-secrets |
