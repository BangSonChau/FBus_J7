import { Bus, CalendarDays, Clock, Info } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { VehicleBadge } from '@/shared/components/VehicleBadge'
import { cn } from '@/shared/lib/utils'
import type { BookingStatus, MyBooking } from '../types'

const STATUS_BADGE: Record<BookingStatus, { label: string; className: string }> = {
  CONFIRMED: { label: 'Đã có chỗ', className: 'bg-emerald-100 text-emerald-800' },
  WAITLISTED: { label: 'Đang chờ', className: 'bg-amber-100 text-amber-800' },
  BOARDED: { label: 'Đã lên xe', className: 'bg-sky-100 text-sky-800' },
  NO_SHOW: { label: 'Vắng mặt', className: 'bg-destructive/10 text-destructive' },
  CANCELLED: { label: 'Đã hủy', className: 'bg-muted text-muted-foreground' },
  EXPIRED: { label: 'Hết hạn', className: 'bg-muted text-muted-foreground' },
}

const TIME_ZONE = 'Asia/Ho_Chi_Minh'
const dateFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: TIME_ZONE,
  weekday: 'short',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
})
const timeFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: TIME_ZONE,
  hour: '2-digit',
  minute: '2-digit',
})

interface BookingCardProps {
  booking: MyBooking
  onRequestCancel?: (booking: MyBooking) => void
  onRequestSwitch?: (booking: MyBooking) => void
}

export function BookingCard({ booking, onRequestCancel, onRequestSwitch }: BookingCardProps) {
  const { trip, status } = booking
  const departure = new Date(trip.departureTime)
  const badge = STATUS_BADGE[status]
  const isActive = status === 'CONFIRMED' || status === 'WAITLISTED'

  return (
    <Card
      size="sm"
      className="rounded-2xl border-border/80 shadow-xs transition-all duration-200 hover:border-primary/40 hover:shadow-md"
    >
      <CardContent className="space-y-3">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div className="flex min-w-0 flex-1 flex-wrap items-center gap-2 rounded-xl bg-orange-50/55 px-3 py-2">
            <span className="flex items-center gap-1.5 font-medium text-foreground">
              <span className="size-2 shrink-0 rounded-full bg-primary" aria-hidden />
              <span className="break-words">{trip.originStop.name}</span>
            </span>
            <span
              className="flex min-w-6 flex-1 items-center gap-1 text-primary/70"
              aria-label="đến"
            >
              <span className="h-px flex-1 border-t border-dashed border-primary/50" />
              <Bus className="size-3.5 shrink-0 text-primary" aria-hidden />
              <span className="h-px flex-1 border-t border-dashed border-primary/50" />
            </span>
            <span className="flex items-center gap-1.5 font-medium text-foreground">
              <span className="break-words">{trip.destinationStop.name}</span>
              <span
                className="size-2 shrink-0 rounded-full border-2 border-primary bg-background"
                aria-hidden
              />
            </span>
          </div>
          <Badge className={cn('shrink-0 font-medium', badge.className)}>
            {badge.label}
            {status === 'WAITLISTED' && booking.waitlistPosition != null
              ? ` #${booking.waitlistPosition}`
              : ''}
          </Badge>
        </div>

        <VehicleBadge vehicle={trip.vehicle} fallbackLabel={trip.vehicleLabel} />

        <dl className="grid grid-cols-1 gap-1.5 rounded-xl bg-muted/45 px-3 py-2 text-sm text-muted-foreground sm:grid-cols-2">
          <div className="flex items-center gap-1.5">
            <CalendarDays className="size-4 shrink-0 text-primary" aria-hidden />
            <dt className="sr-only">Ngày</dt>
            <dd>{dateFormat.format(departure)}</dd>
          </div>
          <div className="flex items-center gap-1.5">
            <Clock className="size-4 shrink-0 text-primary" aria-hidden />
            <dt className="sr-only">Giờ khởi hành</dt>
            <dd className="font-medium text-foreground tabular-nums">
              {timeFormat.format(departure)}
            </dd>
          </div>
        </dl>

        {isActive && (
          <div className="flex flex-wrap items-center justify-between gap-2 pt-0.5">
            {!booking.canCancel ? (
              <p className="flex items-center gap-1.5 text-xs text-muted-foreground">
                <Info className="size-3.5 shrink-0" aria-hidden />
                Đã chốt danh sách, không thể hủy
              </p>
            ) : (
              <span />
            )}
            <div className="flex items-center gap-2">
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={!booking.canCancel}
                onClick={() => onRequestSwitch?.(booking)}
              >
                Đổi chuyến
              </Button>
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={!booking.canCancel}
                onClick={() => onRequestCancel?.(booking)}
                className="border-destructive/30 text-destructive hover:bg-destructive/10 hover:text-destructive disabled:border-border disabled:text-muted-foreground"
              >
                Hủy vé
              </Button>
            </div>
          </div>
        )}
      </CardContent>
    </Card>
  )
}
