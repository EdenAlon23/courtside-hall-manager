import { Link } from 'react-router'
import { t } from '../i18n'

export function NotFoundPage() {
  return (
    <div className="space-y-4 text-center">
      <h1 className="text-2xl font-bold">{t('הדף לא נמצא')}</h1>
      <Link to="/" className="text-brand-600 underline">
        {t('חזרה לדף הבית')}
      </Link>
    </div>
  )
}
