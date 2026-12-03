import type { components } from '@/api/schema'
import type { UserRole } from '@/features/auth/types'

export type NotificationType =
  | 'PICKUP_REMINDER'
  | 'TRIP_RESCHEDULED'
  | 'TRIP_CANCELLED'
  | 'TRIP_VEHICLE_CHANGED'
  | 'STOP_INFO_UPDATED'
  | 'WAITLIST_PROMOTED'
  | 'WAITLIST_EXPIRED'
  | 'NO_SHOW_WARNING'
  | 'BOOKING_RESTRICTED'

export type NotificationItem = Omit<components['schemas']['NotificationResponse'], 'type'> & {
  type: NotificationType
}

export interface NotificationListResult {
  unreadCount: number
  items: NotificationItem[]
}

export type ReadAllResult = components['schemas']['ReadAllResponse']

export const NOTIFICATION_TYPE_LABELS: Record<
  NotificationType,
  { label: string; badgeClassName: string }
> = {
  PICKUP_REMINDER: { label: 'Nhắc giờ đón', badgeClassName: 'bg-sky-100 text-sky-800' },
  TRIP_RESCHEDULED: { label: 'Đổi giờ chạy', badgeClassName: 'bg-amber-100 text-amber-800' },
  TRIP_CANCELLED: { label: 'Hủy chuyến', badgeClassName: 'bg-destructive/10 text-destructive' },
  TRIP_VEHICLE_CHANGED: { label: 'Đổi xe', badgeClassName: 'bg-amber-100 text-amber-800' },
  STOP_INFO_UPDATED: {
    label: 'Đổi thông tin điểm đón',
    badgeClassName: 'bg-amber-100 text-amber-800',
  },
  WAITLIST_PROMOTED: {
    label: 'Có chỗ chính thức',
    badgeClassName: 'bg-emerald-100 text-emerald-800',
  },
  WAITLIST_EXPIRED: { label: 'Hết hạn chờ', badgeClassName: 'bg-muted text-muted-foreground' },
  NO_SHOW_WARNING: { label: 'Cảnh báo vắng mặt', badgeClassName: 'bg-amber-100 text-amber-800' },
  BOOKING_RESTRICTED: {
    label: 'Tạm khóa đặt chỗ',
    badgeClassName: 'bg-destructive/10 text-destructive',
  },
}

export function getNotificationTargetPath(
  notification: NotificationItem,
  role: UserRole | undefined,
): string | null {
  if (!notification.relatedBookingId && !notification.relatedTripId) {
    return null
  }
  if (role === 'ADMIN') return '/admin/trips'
  if (role === 'COORDINATOR') return '/coordinator'
  if (notification.relatedBookingId) return '/my-tickets'
  return '/trips'
}

const dateTimeFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

export function formatNotificationTimeVN(isoDateTime: string): string {
  const date = new Date(isoDateTime)
  if (Number.isNaN(date.getTime())) return isoDateTime
  return dateTimeFormat.format(date)
}
