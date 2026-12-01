import { Navigate, Outlet } from 'react-router-dom'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { ROLE_HOME_PATH } from '@/features/auth/types'

export function GuestRoute() {
  const { isAuthenticated, user } = useAuth()

  if (isAuthenticated && user) {
    return <Navigate to={ROLE_HOME_PATH[user.role]} replace />
  }

  return <Outlet />
}
