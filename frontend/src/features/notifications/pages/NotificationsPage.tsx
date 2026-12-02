import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { AlertCircle, Bell, Check, CheckCheck, ExternalLink, Loader2 } from 'lucide-react'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import {
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useMyNotifications,
} from '../hooks/useNotifications'
import {
  NOTIFICATION_TYPE_LABELS,
  formatNotificationTimeVN,
  getNotificationTargetPath,
  type NotificationItem,
} from '../types'

type NotificationFilter = 'ALL' | 'UNREAD'

export function NotificationsPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const [filter, setFilter] = useState<NotificationFilter>('ALL')

  const { data, isPending, error } = useMyNotifications(filter === 'UNREAD')
  const markRead = useMarkNotificationRead()
  const markAllRead = useMarkAllNotificationsRead()

  const items = data?.items ?? []
  const unreadCount = data?.unreadCount ?? 0

  function handleOpenNotification(item: NotificationItem) {
    if (!item.isRead) {
      markRead.mutate(item.id)
    }
    const targetPath = getNotificationTargetPath(item, user?.role)
    if (targetPath) {
      void navigate(targetPath)
    }
  }

  return (
    <section className="mx-auto w-full max-w-2xl space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-xl font-semibold tracking-tight text-foreground">Thông báo</h1>
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={unreadCount === 0 || markAllRead.isPending}
          onClick={() => markAllRead.mutate()}
        >
          <CheckCheck className="size-4" aria-hidden />
          <span>Đọc tất cả</span>
        </Button>
      </div>

      <div
        role="tablist"
        aria-label="Lọc thông báo"
        className="flex gap-1 rounded-xl border border-border/80 bg-muted/60 p-1"
      >
        {(
          [
            { value: 'ALL', label: 'Tất cả' },
            {
              value: 'UNREAD',
              label: unreadCount > 0 ? `Chưa đọc (${unreadCount})` : 'Chưa đọc',
            },
          ] as const
        ).map((tab) => {
          const selected = filter === tab.value
          return (
            <button
              key={tab.value}
              type="button"
              role="tab"
              aria-selected={selected}
              onClick={() => setFilter(tab.value)}
              className={cn(
                'min-h-9 flex-1 rounded-md px-3 text-sm font-medium transition-colors outline-none focus-visible:ring-3 focus-visible:ring-ring/50',
                selected
                  ? 'bg-background text-foreground shadow-xs'
                  : 'text-muted-foreground hover:text-foreground',
              )}
            >
              {tab.label}
            </button>
          )
        })}
      </div>

      <div role="tabpanel" className="space-y-3">
        {isPending ? (
          <div className="flex items-center justify-center gap-2 py-10 text-sm text-muted-foreground">
            <Loader2 className="size-5 animate-spin" aria-label="Đang tải" />
            <span>Đang tải thông báo...</span>
          </div>
        ) : error ? (
          <div
            role="alert"
            className="flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-3.5 py-3 text-sm text-destructive"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
            <span>{getErrorMessage(error)}</span>
          </div>
        ) : items.length === 0 ? (
          <div className="flex flex-col items-center rounded-2xl border border-dashed border-primary/30 bg-card px-6 py-12 text-center shadow-xs">
            <div className="mb-3 flex size-12 items-center justify-center rounded-2xl bg-primary/10 text-primary">
              <Bell className="size-6" aria-hidden />
            </div>
            <p className="max-w-sm text-sm text-muted-foreground">
              {filter === 'UNREAD'
                ? 'Bạn không có thông báo chưa đọc nào.'
                : 'Bạn chưa có thông báo nào.'}
            </p>
          </div>
        ) : (
          items.map((item) => {
            const typeMeta = NOTIFICATION_TYPE_LABELS[item.type] ?? {
              label: item.type,
              badgeClassName: 'bg-muted text-muted-foreground',
            }
            const targetPath = getNotificationTargetPath(item, user?.role)

            return (
              <Card
                key={item.id}
                size="sm"
                className={cn(
                  'rounded-2xl border-border/80 shadow-xs transition-all',
                  !item.isRead && 'border-primary/35 bg-orange-50/45',
                )}
              >
                <CardContent className="space-y-2.5">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      {!item.isRead && (
                        <span
                          className="size-2 shrink-0 rounded-full bg-primary"
                          aria-label="Chưa đọc"
                        />
                      )}
                      <Badge className={cn('text-[11px] font-medium', typeMeta.badgeClassName)}>
                        {typeMeta.label}
                      </Badge>
                    </div>
                    <span className="text-xs text-muted-foreground">
                      {formatNotificationTimeVN(item.createdAt)}
                    </span>
                  </div>

                  <div className="space-y-1">
                    <h2
                      className={cn(
                        'text-sm text-foreground',
                        item.isRead ? 'font-medium' : 'font-semibold',
                      )}
                    >
                      {item.title}
                    </h2>
                    <p className="text-sm text-muted-foreground">{item.message}</p>
                  </div>

                  <div className="flex flex-wrap items-center justify-end gap-2 pt-0.5">
                    {!item.isRead && (
                      <Button
                        type="button"
                        variant="ghost"
                        size="sm"
                        onClick={() => markRead.mutate(item.id)}
                      >
                        <Check className="size-3.5" aria-hidden />
                        <span>Đánh dấu đã đọc</span>
                      </Button>
                    )}
                    {targetPath && (
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        onClick={() => handleOpenNotification(item)}
                      >
                        <span>Xem chi tiết</span>
                        <ExternalLink className="size-3.5" aria-hidden />
                      </Button>
                    )}
                  </div>
                </CardContent>
              </Card>
            )
          })
        )}
      </div>
    </section>
  )
}
