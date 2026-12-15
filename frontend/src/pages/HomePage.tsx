import { Link } from 'react-router'
import { ApiStatusBadge } from '../components/ApiStatusBadge'
import { useAuth } from '../hooks/useAuth'

const FEATURES = [
  { title: 'השכרת מגרשים', text: 'יומן זמינות לכל מגרש, הזמנות חד-פעמיות וקבועות, בלי הזמנות כפולות.' },
  { title: 'קבוצות ושחקנים', text: 'סגל עם טלפונים, חיוג ו-WhatsApp בלחיצה, שיוך לכמה קבוצות.' },
  { title: 'יומן ואישורי הגעה', text: 'אימונים ומשחקים בתצוגת יום ושבוע, ושחקנים מאשרים הגעה.' },
  { title: 'עוזר AI בעברית', text: '"תזמין מגרש 2 ביום שלישי ב-20:00 לשעתיים" והופ, ההזמנה מוכנה לאישור.' },
] as const

export function HomePage() {
  const { user } = useAuth()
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
        {user ? (
          <div className="space-y-3">
            <p className="text-lg">
              שלום, <span className="font-bold">{user.fullName}</span>
            </p>
            <Link to="/calendar" className="inline-block rounded-xl bg-brand-600 px-5 py-3 font-semibold text-white hover:bg-brand-700">
              ליומן האולם
            </Link>
          </div>
        ) : (
          <div className="flex flex-wrap gap-3">
            <Link to="/login" className="rounded-xl bg-brand-600 px-5 py-3 font-semibold text-white hover:bg-brand-700">
              כניסה לדמו
            </Link>
            <Link to="/calendar" className="rounded-xl bg-white px-5 py-3 font-semibold ring-1 ring-slate-300 hover:bg-slate-50">
              צפייה ביומן הפנוי
            </Link>
          </div>
        )}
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

      <p className="text-sm text-slate-500">ספרינט S2: יומן, הזמנות חד-פעמיות וקבועות, מניעת התנגשויות ותשלומים. קבוצות והודעות לשחקנים מגיעים בספרינט הבא.</p>
    </div>
  )
}
