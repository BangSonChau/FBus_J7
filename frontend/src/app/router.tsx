import { useEffect } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Navigate, Route, Routes, useNavigate } from 'react-router-dom'
import { setUnauthorizedHandler } from '@/api/client'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { LoginPage } from '@/features/auth/pages/LoginPage'
import { ROLE_HOME_PATH } from '@/features/auth/types'
import { MyTicketsPage } from '@/features/bookings/pages/MyTicketsPage'
import { CoordinatorRosterPage } from '@/features/coordinator/pages/CoordinatorRosterPage'
import { CoordinatorTripsPage } from '@/features/coordinator/pages/CoordinatorTripsPage'
import { NotificationsPage } from '@/features/notifications/pages/NotificationsPage'
import { AdminStopsPage } from '@/features/stops/pages/AdminStopsPage'
import { AdminTripsPage } from '@/features/trips/pages/AdminTripsPage'
import { AdminVehiclesPage } from '@/features/vehicles/pages/AdminVehiclesPage'
import { AdminViolationsPage } from '@/features/violations/pages/AdminViolationsPage'
import { JourneyPage } from '@/features/trips/pages/JourneyPage'
import { StudentTripsPage } from '@/features/trips/pages/StudentTripsPage'
import { GuestRoute } from '@/shared/guards/GuestRoute'
import { ProtectedRoute } from '@/shared/guards/ProtectedRoute'
import { AdminLayout } from '@/shared/layouts/AdminLayout'
import { CoordinatorLayout } from '@/shared/layouts/CoordinatorLayout'
import { StudentLayout } from '@/shared/layouts/StudentLayout'
import { ForbiddenPage } from '@/shared/pages/ForbiddenPage'
import { NotFoundPage } from '@/shared/pages/NotFoundPage'

function RoleHomeRedirect() {
  const { isAuthenticated, user } = useAuth()
  if (!isAuthenticated || !user) {
    return <Navigate to="/login" replace />
  }
  return <Navigate to={ROLE_HOME_PATH[user.role]} replace />
}

function RoleAwareLayout() {
  const { user } = useAuth()
  if (user?.role === 'ADMIN') return <AdminLayout />
  if (user?.role === 'COORDINATOR') return <CoordinatorLayout />
  return <StudentLayout />
}

export function AppRouter() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  useEffect(() => {
    setUnauthorizedHandler(() => {
      queryClient.clear()
      void navigate('/login?reason=unauthorized', { replace: true })
    })
    return () => {
      setUnauthorizedHandler(null)
    }
  }, [navigate, queryClient])

  return (
    <Routes>
      <Route path="/" element={<RoleHomeRedirect />} />

      <Route element={<GuestRoute />}>
        <Route path="/login" element={<LoginPage />} />
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['STUDENT']} />}>
        <Route element={<StudentLayout />}>
          <Route path="/trips" element={<StudentTripsPage />} />
          <Route path="/journey" element={<JourneyPage />} />
          <Route path="/my-tickets" element={<MyTicketsPage />} />
        </Route>
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['ADMIN']} />}>
        <Route element={<AdminLayout />}>
          <Route path="/admin/stops" element={<AdminStopsPage />} />
          <Route path="/admin/vehicles" element={<AdminVehiclesPage />} />
          <Route path="/admin/trips" element={<AdminTripsPage />} />
          <Route path="/admin/violations" element={<AdminViolationsPage />} />
        </Route>
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['COORDINATOR']} />}>
        <Route element={<CoordinatorLayout />}>
          <Route path="/coordinator" element={<CoordinatorTripsPage />} />
          <Route path="/coordinator/trips/:tripId" element={<CoordinatorRosterPage />} />
        </Route>
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['STUDENT', 'ADMIN', 'COORDINATOR']} />}>
        <Route element={<RoleAwareLayout />}>
          <Route path="/notifications" element={<NotificationsPage />} />
        </Route>
      </Route>

      <Route path="/forbidden" element={<ForbiddenPage />} />
      <Route path="*" element={<NotFoundPage />} />
    </Routes>
  )
}
