import { Link } from 'react-router'

export function NotFoundPage() {
  return (
    <div className="space-y-4 text-center">
      <h1 className="text-2xl font-bold">הדף לא נמצא</h1>
      <Link to="/" className="text-brand-600 underline">
        חזרה לדף הבית
      </Link>
    </div>
  )
}
