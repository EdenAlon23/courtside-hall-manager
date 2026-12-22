import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { t } from '../i18n'

/**
 * The privacy notice required by the Privacy Protection Law, section 11 (as amended by Amendment 13): who holds the data,
 * what is collected and why, who it is shared with, how long it is kept and how to use the rights of access, correction
 * and deletion. Linked from the footer, the registration form and the add-player form.
 */
export function PrivacyPage() {
  return (
    <article className="mx-auto max-w-2xl space-y-6 text-sm leading-relaxed text-slate-700">
      <header className="space-y-1">
        <h1 className="text-2xl font-black text-slate-900 sm:text-3xl">{t('מדיניות פרטיות')}</h1>
        <p className="text-xs text-slate-500">{t('עודכן לאחרונה: 21.12.2026')}</p>
      </header>

      <Section title={t('מי אחראי על המידע')}>
        <p>{t('בעל המאגר הוא מפעיל האולם שמשתמש ב-Courtside. הגרסה באתר הזה היא דמו של פרויקט גמר אקדמי, וכל הנתונים שמופיעים בה מומצאים.')}</p>
      </Section>

      <Section title={t('איזה מידע נשמר ולמה')}>
        <ul className="list-disc space-y-1 ps-5">
          <li>{t('חשבון משתמש: שם, מייל, טלפון (לא חובה) וסיסמה מוצפנת (Argon2id). משמשים לכניסה ולזיהוי מי הזמין מגרש.')}</li>
          <li>{t('כרטיס שחקן שהמאמן מוסיף: שם וטלפון, ולפי בחירה גם מייל, תאריך לידה ופרטי הורה. משמשים לניהול הקבוצה ולשליחת הודעות על אימונים ומשחקים.')}</li>
          <li>{t('הזמנות ותשלומים: מי הזמין, איזה מגרש, מתי וכמה שולם. אין שמירה של פרטי כרטיס אשראי.')}</li>
          <li>{t('הודעות של מאמנים לשחקנים, כולל המספר שאליו נשלחו.')}</li>
          <li>{t('נתונים טכניים לאבטחה: כתובת IP של התחברות ומונה שימוש בעוזר ה-AI (בלי הטקסט עצמו).')}</li>
        </ul>
        <p>{t('אין חובה חוקית למסור את המידע. בלי שם וטלפון אי אפשר לנהל שחקן בקבוצה, ובלי מייל וסיסמה אי אפשר לפתוח חשבון.')}</p>
      </Section>

      <Section title={t('קטינים')}>
        <p>{t('בקבוצות נוער המאמן מזין את פרטי השחקנים. הסכמה לקבלת SMS או WhatsApp עבור קטין ניתנת על ידי הורה או אפוטרופוס, והמערכת שומרת מי נתן אותה ומתי.')}</p>
      </Section>

      <Section title={t('הודעות SMS ו-WhatsApp')}>
        <p>{t('הודעות נשלחות לטלפון רק למי שנתן הסכמה, לפי סעיף 30א לחוק התקשורת. בלי הסכמה ההודעה מופיעה רק באפליקציה. אפשר לבטל את ההסכמה בכל רגע דרך המאמן.')}</p>
      </Section>

      <Section title={t('עם מי המידע משותף')}>
        <p>{t('המידע לא נמכר ולא משמש לפרסום. הוא נשמר אצל ספקי תשתית שפועלים בשבילנו בלבד:')}</p>
        <ul className="list-disc space-y-1 ps-5">
          <li>{t('Neon: מסד הנתונים, בפרנקפורט (האיחוד האירופי).')}</li>
          <li>{t('Render: שרת ה-API, בפרנקפורט (האיחוד האירופי).')}</li>
          <li>{t('Vercel: אתר האינטרנט.')}</li>
          <li>{t('Anthropic (ארה"ב): מעבד את הטקסט שכותבים לעוזר ה-AI כדי להבין בקשת הזמנה או לנסח הודעה. לא נשלחים אליו טלפונים, והטקסט לא נשמר אצלנו. מומלץ לא לכתוב לעוזר פרטים אישיים.')}</li>
        </ul>
      </Section>

      <Section title={t('כמה זמן המידע נשמר')}>
        <ul className="list-disc space-y-1 ps-5">
          <li>{t('כרטיס שחקן: עד שהמאמן מסיר אותו מהקבוצה האחרונה שלו, ואז הוא נמחק לצמיתות.')}</li>
          <li>{t('הודעות: 12 חודשים, ואז נמחקות אוטומטית.')}</li>
          <li>{t('נתוני התחברות (כולל כתובת IP): עד 30 יום אחרי שפג תוקפם.')}</li>
          <li>{t('מונה שימוש ב-AI: 90 יום.')}</li>
          <li>{t('יומן ביקורת (מי ניגש למידע, מתי ומאיזו כתובת IP): 12 חודשים. אי אפשר לערוך אותו.')}</li>
          <li>{t('גיבויים מוצפנים של המאגר: 56 יום.')}</li>
          <li>{t('הזמנות ותשלומים: 7 שנים, לפי חובת שמירת רשומות חשבונאיות. אחרי מחיקת חשבון הן נשארות בלי פרטים מזהים.')}</li>
        </ul>
      </Section>

      <Section title={t('הזכויות שלך')}>
        <ul className="list-disc space-y-1 ps-5">
          <li>{t('עיון: בעמוד הפרופיל אפשר להוריד קובץ עם כל המידע שנשמר עליך.')}</li>
          <li>{t('תיקון: את השם והטלפון אפשר לעדכן בפרופיל. פרטים בכרטיס שחקן מתקן המאמן.')}</li>
          <li>{t('מחיקה: בעמוד הפרופיל אפשר למחוק את החשבון. שחקן בלי חשבון יכול לבקש מהמאמן להסיר אותו מהקבוצה, ואז הפרטים נמחקים.')}</li>
        </ul>
        <p>{t('לכל בקשה אחרת אפשר לפנות למנהל האולם. אם הפנייה לא נענתה, אפשר להגיש תלונה לרשות להגנת הפרטיות.')}</p>
      </Section>

      <Section title={t('אבטחה')}>
        <p>{t('כל התעבורה מוצפנת (HTTPS), סיסמאות נשמרות רק כגיבוב, ורק מנהל האולם והמאמן של הקבוצה רואים את פרטי השחקנים.')}</p>
      </Section>

      <p>
        <Link to="/register" className="font-semibold text-brand-700 underline">
          {t('חזרה להרשמה')}
        </Link>
      </p>
    </article>
  )
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="space-y-2">
      <h2 className="text-lg font-bold text-slate-900">{title}</h2>
      {children}
    </section>
  )
}
