import { Link } from 'react-router'
import { PageHeader } from '../components/PageHeader'
import { t } from '../i18n'

export function NotFoundPage() {
  return (
    <div className="space-y-4 text-center">
      <PageHeader className="justify-center" title={t('הדף לא נמצא')} />
      <Link to="/" className="text-brand-600 underline">
        {t('חזרה לדף הבית')}
      </Link>
    </div>
  )
}
