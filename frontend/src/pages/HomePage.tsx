import { ApiStatusBadge } from '../components/ApiStatusBadge'

const FEATURES = [
  { title: 'השכרת מגרשים', text: 'יומן זמינות לכל מגרש, הזמנות חד-פעמיות וקבועות, בלי הזמנות כפולות.' },
  { title: 'קבוצות ושחקנים', text: 'סגל עם טלפונים, חיוג ו-WhatsApp בלחיצה, שיוך לכמה קבוצות.' },
  { title: 'יומן ואישורי הגעה', text: 'אימונים ומשחקים בתצוגת יום ושבוע, ושחקנים מאשרים הגעה.' },
  { title: 'עוזר AI בעברית', text: '"תזמין מגרש 2 ביום שלישי ב-20:00 לשעתיים" והופ, ההזמנה מוכנה לאישור.' },
] as const

export function HomePage() {
  return (
    <div className="space-y-10">
      <section className="space-y-4">
        <h1 className="text-3xl font-extrabold leading-tight sm:text-4xl">
          ניהול אולם כדורסל, <span className="text-brand-600">בלי WhatsApp ו-Excel</span>
        </h1>
        <p className="max-w-2xl text-lg text-slate-600">
          Courtside מרכזת במקום אחד את השכרת המגרשים, הקבוצות, השחקנים, היומן וההודעות לשחקנים.
        </p>
        <ApiStatusBadge />
      </section>

      <section aria-labelledby="features-heading">
        <h2 id="features-heading" className="sr-only">
          יכולות
        </h2>
        <ul className="grid gap-4 sm:grid-cols-2">
          {FEATURES.map((feature) => (
            <li key={feature.title} className="rounded-2xl bg-white p-5 shadow-sm ring-1 ring-slate-200">
              <h3 className="mb-1 font-bold">{feature.title}</h3>
              <p className="text-sm text-slate-600">{feature.text}</p>
            </li>
          ))}
        </ul>
      </section>

      <p className="text-sm text-slate-500">גרסת תשתית (ספרינט S0). המסכים עצמם נבנים בספרינטים הבאים.</p>
    </div>
  )
}
