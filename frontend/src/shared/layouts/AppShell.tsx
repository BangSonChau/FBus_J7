import { useState, type ReactNode } from 'react'
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom'
import { Bus, LogOut, Menu, X } from 'lucide-react'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { ROLE_HOME_PATH, ROLE_LABELS } from '@/features/auth/types'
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

export function AppShell({ navItems }: AppShellProps) {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false)

  const homePath = user ? ROLE_HOME_PATH[user.role] : '/login'

  function handleLogout() {
    logout()
    setMobileMenuOpen(false)
    void navigate('/login', { replace: true })
  }

  return (
    <div className="flex min-h-svh flex-col bg-muted/20">
      <header className="sticky top-0 z-40 border-b border-border bg-background/95 backdrop-blur">
        <div className="mx-auto flex h-14 max-w-6xl items-center justify-between gap-4 px-4">
          <div className="flex items-center gap-6">
            <Link
              to={homePath}
              className="flex items-center gap-2 font-semibold tracking-tight text-foreground"
            >
              <span className="flex size-8 items-center justify-center rounded-lg bg-primary text-primary-foreground">
                <Bus className="size-4" />
              </span>
              <span>F-BUS</span>
            </Link>

            <nav aria-label="Điều hướng chính" className="hidden items-center gap-1 md:flex">
              {navItems.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  className={({ isActive }) =>
                    cn(
                      'inline-flex items-center gap-2 rounded-lg px-3 py-1.5 text-sm font-medium transition-colors',
                      isActive
                        ? 'bg-secondary text-secondary-foreground'
                        : 'text-muted-foreground hover:bg-muted hover:text-foreground',
                    )
                  }
                >
                  {item.icon}
                  <span>{item.label}</span>
                </NavLink>
              ))}
            </nav>
          </div>

          <div className="hidden items-center gap-3 md:flex">
            {user && (
              <div className="flex items-center gap-2">
                <span className="max-w-44 truncate text-sm font-medium text-foreground">
                  {user.fullName}
                </span>
                <Badge variant="secondary">{ROLE_LABELS[user.role]}</Badge>
              </div>
            )}
            <Button variant="outline" size="sm" onClick={handleLogout}>
              <LogOut className="size-4" />
              <span>Đăng xuất</span>
            </Button>
          </div>

          <Button
            type="button"
            variant="ghost"
            size="icon"
            className="md:hidden"
            aria-label={mobileMenuOpen ? 'Đóng menu' : 'Mở menu'}
            aria-expanded={mobileMenuOpen}
            onClick={() => setMobileMenuOpen((prev) => !prev)}
          >
            {mobileMenuOpen ? <X className="size-5" /> : <Menu className="size-5" />}
          </Button>
        </div>

        {mobileMenuOpen && (
          <div className="border-t border-border bg-background px-4 py-3 md:hidden">
            <nav aria-label="Điều hướng di động" className="flex flex-col gap-1">
              {navItems.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  onClick={() => setMobileMenuOpen(false)}
                  className={({ isActive }) =>
                    cn(
                      'flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm font-medium transition-colors',
                      isActive
                        ? 'bg-secondary text-secondary-foreground'
                        : 'text-muted-foreground hover:bg-muted hover:text-foreground',
                    )
                  }
                >
                  {item.icon}
                  <span>{item.label}</span>
                </NavLink>
              ))}
            </nav>

            <div className="mt-3 flex items-center justify-between gap-3 border-t border-border pt-3">
              {user && (
                <div className="min-w-0">
                  <p className="truncate text-sm font-medium text-foreground">{user.fullName}</p>
                  <div className="mt-0.5 flex items-center gap-1.5">
                    <Badge variant="secondary">{ROLE_LABELS[user.role]}</Badge>
                    <span className="truncate text-xs text-muted-foreground">{user.email}</span>
                  </div>
                </div>
              )}
              <Button variant="outline" size="sm" onClick={handleLogout} className="shrink-0">
                <LogOut className="size-4" />
                <span>Đăng xuất</span>
              </Button>
            </div>
          </div>
        )}
      </header>

      <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-6">
        <Outlet />
      </main>
    </div>
  )
}
