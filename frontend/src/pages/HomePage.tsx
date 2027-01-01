import { lazy, Suspense } from 'react'
import { Link } from 'react-router'
import { Basketball } from '../components/Basketball'
import { ApiStatusBadge } from '../components/ApiStatusBadge'
import { BallLoader } from '../components/BallLoader'
import { useAuth } from '../hooks/useAuth'
import { DirectionsLinks } from '../components/ExternalLinks'
import { t } from '../i18n'

const FEATURES = [
  { icon: '📅', title: t('השכרת מגרשים'), text: t('יומן זמינות לכל מגרש, הזמנות חד-פעמיות וקבועות, ואפס הזמנות כפולות גם תחת עומס.') },
  { icon: '👥', title: t('קבוצות ושחקנים'), text: t('סגל עם טלפונים, חיוג ו-WhatsApp בלחיצה, ושחקן אחד בכמה קבוצות.') },
  { icon: '✅', title: t('יומן ואישורי הגעה'), text: t('אימונים ומשחקים בלו״ז של כל שחקן, אישור הגעה בלחיצה ותזכורת רק למי שלא ענה.') },
  { icon: '✨', title: t('עוזר AI בעברית ובאנגלית'), text: t('"מגרש 2 ביום שלישי ב-20:00 לשעתיים" והופ: הצעה עם מחיר וזמינות, ואתם מאשרים.') },
] as const

const STATS = [
  { value: '0', label: t('הזמנות כפולות') },
  { value: 'AI', label: t('הזמנה במילים שלכם') },
  { value: '4', label: t('ערוצי הודעה') },
] as const

const primaryLink =
  'inline-flex min-h-12 items-center rounded-xl bg-brand-600 bg-[linear-gradient(180deg,rgb(255_255_255/0.14),transparent)] px-6 font-semibold text-snow shadow-glow transition hover:bg-brand-800 active:scale-[0.97]'

// Visitors never download the personal page.
const HomeDashboard = lazy(() => import('../components/home/HomeDashboard').then((m) => ({ default: m.HomeDashboard })))

/** `/`: the personal page for a signed-in user, the marketing page for a visitor. */
export function HomePage() {
  const { user, status } = useAuth()
  // The session is being restored (only when this browser had one): wait, instead of flashing the marketing page.
  if (status === 'loading') return <BallLoader />
  if (!user) return <MarketingPage />
  return (
    <Suspense fallback={<BallLoader />}>
      <HomeDashboard key={user.id} user={user} />
    </Suspense>
  )
}

function MarketingPage() {
  return (
    <div className="space-y-12">
      <section className="relative grid items-center gap-8 pt-4 sm:grid-cols-[1.3fr_1fr] sm:pt-10">
        <div className="animate-rise space-y-5">
          <p className="inline-flex items-center gap-2 rounded-full bg-brand-600/15 px-3 py-1 text-xs font-semibold tracking-wide text-brand-300 ring-1 ring-brand-500/30">
            <span aria-hidden="true" className="size-1.5 rounded-full bg-brand-500 shadow-[0_0_8px_var(--color-brand-500)]" />
            {t('ניהול אולם כדורסל · Courtside')}
          </p>
          <h1 className="text-4xl leading-[1.1] font-black sm:text-5xl lg:text-6xl">
            {t('האולם שלך,')}
            <br />
            <span className="bg-[linear-gradient(90deg,#fdba74,#f97316_45%,#ea580c)] bg-clip-text text-transparent">
              {t('בלי WhatsApp')} <span className="whitespace-nowrap">{t('ו-Excel')}</span>
            </span>
          </h1>
          <p className="max-w-xl text-lg text-slate-600">{t('מגרשים, קבוצות, שחקנים, יומן והודעות במקום אחד, עם עוזר AI שמבין עברית ואנגלית.')}</p>
          <ApiStatusBadge />
          <DirectionsLinks />
          <div className="flex flex-wrap gap-3">
            <Link to="/login" className={primaryLink}>
              {t('כניסה לדמו')}
            </Link>
            <Link
              to="/calendar"
              className="inline-flex min-h-12 items-center rounded-xl bg-white px-6 font-semibold ring-1 ring-slate-300 transition hover:ring-brand-500/60"
            >
              {t('צפייה ביומן הפנוי')}
            </Link>
          </div>
        </div>
        <HeroCourt />
      </section>

      <section aria-label={t('במספרים')} className="grid grid-cols-3 gap-3">
        {STATS.map((stat) => (
          <div key={stat.label} className="card rounded-2xl p-4 text-center shadow-sm ring-1 ring-slate-200">
            <p className="font-display text-2xl font-black text-brand-700 tabular-nums sm:text-3xl">{stat.value}</p>
            <p className="text-xs text-slate-500 sm:text-sm">{stat.label}</p>
          </div>
        ))}
      </section>

      <section aria-labelledby="features-heading">
        <h2 id="features-heading" className="sr-only">
          {t('יכולות')}
        </h2>
        <ul className="grid gap-4 sm:grid-cols-2">
          {FEATURES.map((feature) => (
            <li key={feature.title} className="card rounded-2xl p-5 shadow-sm ring-1 ring-slate-200">
              <span
                aria-hidden="true"
                className="mb-3 grid size-10 place-items-center rounded-xl bg-brand-600/15 text-xl ring-1 ring-brand-500/30"
              >
                {feature.icon}
              </span>
              <h3 className="mb-1 font-bold">{feature.title}</h3>
              <p className="text-sm text-slate-600">{feature.text}</p>
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}

/** A half court drawn line by line on load, with a ball dropping into the hoop. Pure decoration. */
function HeroCourt() {
  return (
    <div aria-hidden="true" className="relative mx-auto w-full max-w-sm">
      <div className="absolute inset-6 rounded-full bg-brand-500/20 blur-3xl" />
      <svg
        viewBox="0 0 300 280"
        className="court-draw relative w-full"
        fill="none"
        stroke="#F97316"
        strokeWidth="2.5"
        strokeLinecap="round"
      >
        <rect x="6" y="6" width="288" height="268" rx="6" pathLength={1} />
        <path d="M24 274V190a126 126 0 0 1 252 0v84" pathLength={1} style={{ animationDelay: '200ms' }} />
        <rect x="100" y="160" width="100" height="114" pathLength={1} style={{ animationDelay: '400ms' }} />
        <circle cx="150" cy="160" r="38" pathLength={1} style={{ animationDelay: '600ms' }} />
        <path d="M128 248h44" pathLength={1} style={{ animationDelay: '800ms' }} />
        <circle cx="150" cy="236" r="7" pathLength={1} style={{ animationDelay: '900ms' }} />
      </svg>
      <Basketball className="hero-ball absolute top-[28%] left-1/2 size-16 -translate-x-1/2 drop-shadow-[0_0_24px_rgb(249_115_22/0.7)]" />
    </div>
  )
}
