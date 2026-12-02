import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { AlertCircle, Bell, CheckCheck, Loader2 } from 'lucide-react'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { Button } from '@/shared/components/ui/button'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import {
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useMyNotifications,
} from '../hooks/useNotifications'
import {
  formatNotificationTimeVN,
  getNotificationTargetPath,
  type NotificationItem,
} from '../types'

const MAX_POPOVER_ITEMS = 5

export function NotificationBell() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const containerRef = useRef<HTMLDivElement>(null)

  const { data, isPending, error } = useMyNotifications(false)
  const markRead = useMarkNotificationRead()
  const markAllRead = useMarkAllNotificationsRead()

  useEffect(() => {
    if (!open) return

    function handlePointerDown(event: MouseEvent) {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setOpen(false)
      }
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setOpen(false)
      }
    }

    document.addEventListener('mousedown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [open])

  if (!user) return null

  const unreadCount = data?.unreadCount ?? 0
  const badgeText = unreadCount > 99 ? '99+' : String(unreadCount)
  const recentItems = (data?.items ?? []).slice(0, MAX_POPOVER_ITEMS)

  function handleSelectNotification(item: NotificationItem) {
    if (!item.isRead) {
      markRead.mutate(item.id)
    }
    setOpen(false)
    const targetPath = getNotificationTargetPath(item, user?.role)
    void navigate(targetPath ?? '/notifications')
  }

  return (
    <div ref={containerRef} className="relative">
      <Button
        type="button"
        variant="ghost"
        size="icon-sm"
        aria-label="Thông báo"
        aria-expanded={open}
        aria-haspopup="dialog"
        onClick={() => setOpen((prev) => !prev)}
        className="relative text-muted-foreground hover:text-foreground"
      >
        <Bell className="size-4" aria-hidden />
        {unreadCount > 0 && (
          <span
            data-testid="notification-badge"
            className="absolute -top-1 -right-1 flex h-4 min-w-4 items-center justify-center rounded-full bg-primary px-1 text-[10px] leading-none font-semibold text-primary-foreground tabular-nums"
          >
            {badgeText}
          </span>
        )}
      </Button>

      {open && (
        <div
          role="dialog"
          aria-label="Thông báo mới"
          className="fixed inset-x-3 top-16 z-50 rounded-2xl border border-border/80 bg-popover text-popover-foreground shadow-lg sm:absolute sm:inset-x-auto sm:top-full sm:right-0 sm:mt-2 sm:w-96"
        >
          <div className="flex items-center justify-between border-b border-border/70 px-4 py-3">
            <div className="flex items-center gap-2">
              <h2 className="text-sm font-semibold text-foreground">Thông báo</h2>
              {unreadCount > 0 && (
                <span className="rounded-full bg-primary/15 px-2 py-0.5 text-[11px] font-medium text-primary">
                  {unreadCount} chưa đọc
                </span>
              )}
            </div>
            {unreadCount > 0 && (
              <button
                type="button"
                onClick={() => markAllRead.mutate()}
                disabled={markAllRead.isPending}
                className="inline-flex items-center gap-1 text-xs font-medium text-primary hover:underline disabled:opacity-50"
              >
                <CheckCheck className="size-3.5" aria-hidden />
                <span>Đọc tất cả</span>
              </button>
            )}
          </div>

          <div className="max-h-80 overflow-y-auto">
            {isPending ? (
              <div className="flex items-center justify-center gap-2 py-8 text-xs text-muted-foreground">
                <Loader2 className="size-4 animate-spin" aria-hidden />
                <span>Đang tải thông báo...</span>
              </div>
            ) : error ? (
              <div className="flex items-start gap-2 px-4 py-6 text-xs text-destructive">
                <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
                <span>{getErrorMessage(error)}</span>
              </div>
            ) : recentItems.length === 0 ? (
              <div className="px-4 py-8 text-center text-xs text-muted-foreground">
                Bạn chưa có thông báo nào.
              </div>
            ) : (
              <ul className="divide-y divide-border/60">
                {recentItems.map((item) => (
                  <li key={item.id}>
                    <button
                      type="button"
                      onClick={() => handleSelectNotification(item)}
                      className={cn(
                        'flex w-full items-start gap-2.5 px-4 py-3 text-left transition-colors hover:bg-muted/50',
                        !item.isRead && 'bg-orange-50/55',
                      )}
                    >
                      <span
                        className={cn(
                          'mt-1.5 size-2 shrink-0 rounded-full',
                          item.isRead ? 'bg-transparent' : 'bg-primary',
                        )}
                        aria-hidden
                      />
                      <div className="min-w-0 flex-1 space-y-0.5">
                        <p
                          className={cn(
                            'truncate text-xs',
                            item.isRead
                              ? 'font-medium text-foreground'
                              : 'font-semibold text-foreground',
                          )}
                        >
                          {item.title}
                        </p>
                        <p className="line-clamp-2 text-xs text-muted-foreground">{item.message}</p>
                        <p className="text-[11px] text-muted-foreground/80">
                          {formatNotificationTimeVN(item.createdAt)}
                        </p>
                      </div>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>

          <div className="border-t border-border/70 px-4 py-2.5 text-center">
            <Link
              to="/notifications"
              onClick={() => setOpen(false)}
              className="text-xs font-medium text-primary hover:underline"
            >
              Xem tất cả
            </Link>
          </div>
        </div>
      )}
    </div>
  )
}
