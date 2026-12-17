import { Navigate, Outlet, useLocation } from 'react-router-dom'
import PageSpinner from '../../components/ui/PageSpinner'
import { useAuth } from './useAuth'

// Anyone who is not logged in goes to /login, and returns to this page after logging in
export default function ProtectedRoute() {
  const { member, isLoading } = useAuth()
  const location = useLocation()

  if (isLoading) return <PageSpinner />
  if (!member) return <Navigate to="/login" replace state={{ from: location }} />
  return <Outlet />
}
