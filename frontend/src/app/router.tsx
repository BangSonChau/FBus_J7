import { useEffect } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Navigate, Route, Routes, useNavigate } from 'react-router-dom'
import { setUnauthorizedHandler } from '@/api/client'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { LoginPage } from '@/features/auth/pages/LoginPage'
import { ROLE_HOME_PATH } from '@/features/auth/types'
import { GuestRoute } from '@/shared/guards/GuestRoute'
import { ProtectedRoute } from '@/shared/guards/ProtectedRoute'
import { AdminLayout } from '@/shared/layouts/AdminLayout'
import { CoordinatorLayout } from '@/shared/layouts/CoordinatorLayout'
import { StudentLayout } from '@/shared/layouts/StudentLayout'
import { ForbiddenPage } from '@/shared/pages/ForbiddenPage'
import { NotFoundPage } from '@/shared/pages/NotFoundPage'
import { PlaceholderPage } from '@/shared/pages/PlaceholderPage'

function RoleHomeRedirect() {
  const { isAuthenticated, user } = useAuth()
  if (!isAuthenticated || !user) {
    return <Navigate to="/login" replace />
  }
  return <Navigate to={ROLE_HOME_PATH[user.role]} replace />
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
          <Route
            path="/trips"
            element={
              <PlaceholderPage
                title="Tra cứu & Đặt chỗ chuyến xe"
                description="Màn hình tra cứu chuyến theo ngày, chiều di chuyển và đặt chỗ sẽ được tích hợp ở issue #12."
                badgeText="Phase 1 · Issue #12"
              />
            }
          />
          <Route
            path="/my-tickets"
            element={
              <PlaceholderPage
                title="Vé của tôi"
                description="Màn hình theo dõi trạng thái vé đã đặt và thứ tự hàng chờ sẽ được tích hợp ở issue #13."
                badgeText="Phase 1 · Issue #13"
              />
            }
          />
        </Route>
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['ADMIN']} />}>
        <Route element={<AdminLayout />}>
          <Route
            path="/admin/stops"
            element={
              <PlaceholderPage
                title="Quản lý điểm tập kết"
                description="Màn hình thêm, sửa và bật/tắt trạng thái các trạm xe bus sẽ được tích hợp ở issue #14."
                badgeText="Phase 1 · Issue #14"
              />
            }
          />
          <Route
            path="/admin/trips"
            element={
              <PlaceholderPage
                title="Mở chuyến xe mới"
                description="Màn hình khởi tạo và mở đăng ký chuyến xe theo lịch sẽ được tích hợp ở issue #15."
                badgeText="Phase 1 · Issue #15"
              />
            }
          />
        </Route>
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['COORDINATOR']} />}>
        <Route element={<CoordinatorLayout />}>
          <Route
            path="/coordinator"
            element={
              <PlaceholderPage
                title="Điều phối chuyến & Điểm danh"
                description="Khu vực xem danh sách có chỗ/hàng chờ và điểm danh sinh viên lên xe sẽ được mở ở Phase 3."
                badgeText="Chờ Phase 3"
              />
            }
          />
        </Route>
      </Route>

      <Route path="/forbidden" element={<ForbiddenPage />} />
      <Route path="*" element={<NotFoundPage />} />
    </Routes>
  )
}
