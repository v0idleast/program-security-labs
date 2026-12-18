import { Link } from 'react-router'

export function NotFoundPage() {
  return (
    <div className="space-y-3 py-16 text-center">
      <p className="text-sm font-semibold text-indigo-600 dark:text-indigo-400">404</p>
      <h1 className="text-2xl font-bold">Page not found</h1>
      <Link to="/" className="inline-block text-sm font-medium text-indigo-600 hover:underline dark:text-indigo-400">
        Back to home
      </Link>
    </div>
  )
}
