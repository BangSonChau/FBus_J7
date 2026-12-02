import type { ReactNode } from 'react'
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom'
import { LogOut } from 'lucide-react'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { ROLE_HOME_PATH, ROLE_LABELS } from '@/features/auth/types'
import { NotificationBell } from '@/features/notifications/components/NotificationBell'
import { FBusLogo } from '@/shared/components/FBusLogo'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { cn } from '@/shared/lib/utils'

export interface NavItem {
  to: string
  label: string
  icon: ReactNode
}

interface AppShellProps {
  navItems: NavItem[]
}

function getInitials(fullName: string): string {
  const parts = fullName.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) return 'U'
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase()
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase()
}

export function AppShell({ navItems }: AppShellProps) {
  const { user, logout } = useAuth()
  const navigate = useNavigate()

  const homePath = user ? ROLE_HOME_PATH[user.role] : '/login'

  function handleLogout() {
    logout()
    void navigate('/login', { replace: true })
  }

  return (
    <div className="flex min-h-svh flex-col bg-gradient-to-b from-orange-50/45 via-background to-amber-50/25">
      {/* Header tối giản cố định */}
      <header className="sticky top-0 z-40 border-b border-border/70 bg-background/85 backdrop-blur-md">
        <div className="mx-auto flex h-14 max-w-6xl items-center justify-between gap-3 px-4 sm:px-6">
          <div className="flex items-center gap-5">
            <Link
              to={homePath}
              className="flex items-center gap-2.5 font-semibold tracking-tight text-foreground transition-opacity hover:opacity-85"
            >
              <FBusLogo size="sm" />
              <span className="text-[15px]">F-BUS</span>
            </Link>

            {/* Thanh điều hướng dạng segmented pill trên máy tính */}
            <nav
              aria-label="Điều hướng chính"
              className="hidden items-center gap-1 rounded-xl bg-muted/70 p-1 md:flex"
            >
              {navItems.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  className={({ isActive }) =>
                    cn(
                      'inline-flex items-center gap-2 rounded-lg px-3 py-1.5 text-sm font-medium transition-all',
                      isActive
                        ? 'bg-background text-foreground shadow-xs'
                        : 'text-muted-foreground hover:text-foreground',
                    )
                  }
                >
                  {item.icon}
                  <span>{item.label}</span>
                </NavLink>
              ))}
            </nav>
          </div>

          {/* Thông báo + thông tin người dùng + nút đăng xuất */}
          <div className="flex min-w-0 items-center gap-2 sm:gap-3">
            <NotificationBell />
            {user && (
              <div className="flex min-w-0 items-center gap-2">
                <span
                  className="flex size-7 shrink-0 items-center justify-center rounded-full bg-primary/15 text-xs font-semibold text-primary"
                  aria-hidden="true"
                >
                  {getInitials(user.fullName)}
                </span>
                <div className="flex min-w-0 flex-col sm:flex-row sm:items-center sm:gap-2">
                  <span className="max-w-28 truncate text-xs font-medium text-foreground sm:max-w-44 sm:text-sm">
                    {user.fullName}
                  </span>
                  <Badge
                    variant="outline"
                    className="hidden text-[11px] font-normal sm:inline-flex"
                  >
                    {ROLE_LABELS[user.role]}
                  </Badge>
                </div>
              </div>
            )}

            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={handleLogout}
              aria-label="Đăng xuất"
              className="shrink-0 text-muted-foreground hover:text-foreground"
            >
              <LogOut className="size-4" />
              <span className="hidden sm:inline">Đăng xuất</span>
            </Button>
          </div>
        </div>
      </header>

      {/* Vùng nội dung chính — chừa khoảng đáy cho thanh tab điện thoại */}
      <main className="mx-auto w-full max-w-6xl flex-1 px-4 pt-6 pb-24 sm:px-6 md:py-8">
        <Outlet />
      </main>

      {/* Thanh điều hướng dưới cùng tiện bấm bằng ngón cái trên điện thoại */}
      <nav
        aria-label="Điều hướng di động"
        className="fixed inset-x-0 bottom-0 z-40 border-t border-border/80 bg-background/95 backdrop-blur-md md:hidden"
      >
        <div
          className={cn(
            'mx-auto grid max-w-md px-2 py-1.5',
            navItems.length === 1 ? 'grid-cols-1' : 'grid-cols-2',
          )}
        >
          {navItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              className={({ isActive }) =>
                cn(
                  'flex flex-col items-center justify-center gap-1 rounded-xl py-2 text-xs font-medium transition-colors',
                  isActive ? 'bg-muted/80 text-foreground' : 'text-muted-foreground',
                )
              }
            >
              {item.icon}
              <span>{item.label}</span>
            </NavLink>
          ))}
        </div>
      </nav>
    </div>
  )
}
