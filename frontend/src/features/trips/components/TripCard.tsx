import { Bus, Clock, MapPin, Ticket, Users } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { VehicleBadge } from '@/shared/components/VehicleBadge'
import { cn } from '@/shared/lib/utils'
import {
  BOOKING_STATUS_LABELS,
  DIRECTION_LABELS,
  TRIP_STATUS_LABELS,
  formatTimeVN,
  type MyTripBooking,
  type TripSummary,
} from '../types'

interface TripCardProps {
  trip: TripSummary
  isBooking: boolean
  canViewRoute?: boolean
  onBook: (trip: TripSummary, joinWaitlistIfFull: boolean) => void
  onViewRoute?: (trip: TripSummary) => void
}

function formatMyBookingBadge(booking: MyTripBooking): string {
  if (booking.status === 'WAITLISTED') {
    return booking.waitlistPosition !== null ? `Đang chờ #${booking.waitlistPosition}` : 'Đang chờ'
  }
  return BOOKING_STATUS_LABELS[booking.status]
}

export function TripCard({
  trip,
  isBooking,
  canViewRoute = false,
  onBook,
  onViewRoute,
}: TripCardProps) {
  const isOpen = trip.status === 'OPEN'
  const hasMyBooking = trip.myBooking !== null
  const isFull = trip.availableSeats <= 0
  const showEstimatedRoute = Boolean(trip.estimatedArrivalTime && canViewRoute && onViewRoute)
  const bookedRatio =
    trip.capacity > 0
      ? Math.min(100, Math.round(((trip.capacity - trip.availableSeats) / trip.capacity) * 100))
      : 100
  const lowSeats = trip.capacity > 0 && trip.availableSeats > 0 && trip.availableSeats <= 5

  return (
    <Card className="rounded-2xl border-border/80 shadow-xs transition-all duration-200 hover:border-primary/40 hover:shadow-md">
      <CardContent className="flex h-full flex-col justify-between gap-4 pt-5">
        <div className="space-y-3.5">
          <div className="flex flex-wrap items-start justify-between gap-2">
            <div className="space-y-1">
              <div className="flex items-center gap-2">
                <Clock className="size-5 shrink-0 text-primary" aria-hidden="true" />
                <span className="text-2xl leading-none font-bold tracking-tight text-foreground tabular-nums">
                  {formatTimeVN(trip.departureTime)}
                </span>
              </div>
              {showEstimatedRoute && trip.estimatedArrivalTime && (
                <div className="flex flex-wrap items-center gap-2">
                  <span className="text-xs font-medium text-muted-foreground">
                    Dự kiến đến {formatTimeVN(trip.estimatedArrivalTime)}
                  </span>
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    className="h-auto px-2 py-0.5 text-xs text-primary"
                    onClick={() => onViewRoute?.(trip)}
                  >
                    <MapPin className="mr-1 size-3.5" aria-hidden="true" />
                    Xem tuyến
                  </Button>
                </div>
              )}
              <div className="flex flex-wrap items-center gap-1.5">
                <Badge variant="outline" className="font-mono text-xs">
                  {trip.tripCode}
                </Badge>
                <Badge variant="outline" className="text-xs">
                  {DIRECTION_LABELS[trip.direction]}
                </Badge>
              </div>
            </div>
            <Badge
              variant={isOpen ? 'default' : 'secondary'}
              className={isOpen ? 'text-xs' : 'text-xs text-muted-foreground'}
            >
              {TRIP_STATUS_LABELS[trip.status]}
            </Badge>
          </div>

          {/* Tuyến đường kiểu trạm đầu ● - - 🚌 - - ● trạm cuối */}
          <div className="space-y-1.5 rounded-xl bg-orange-50/55 px-3 py-2.5 dark:bg-muted/40">
            <div className="flex items-center gap-2 text-sm font-semibold text-foreground sm:text-base">
              <span className="flex items-center gap-1.5">
                <span className="size-2 shrink-0 rounded-full bg-primary" aria-hidden="true" />
                <span>{trip.originStop.name}</span>
              </span>
              <span
                className="flex min-w-8 flex-1 items-center gap-1 text-primary/70"
                aria-hidden="true"
              >
                <span className="h-px flex-1 border-t border-dashed border-primary/50" />
                <Bus className="size-3.5 shrink-0 text-primary" />
                <span className="h-px flex-1 border-t border-dashed border-primary/50" />
              </span>
              <span className="flex items-center gap-1.5 text-right">
                <span>{trip.destinationStop.name}</span>
                <span
                  className="size-2 shrink-0 rounded-full border-2 border-primary bg-background"
                  aria-hidden="true"
                />
              </span>
            </div>
            <VehicleBadge vehicle={trip.vehicle} fallbackLabel={trip.vehicleLabel} />
          </div>

          <div className="space-y-2 rounded-xl bg-muted/45 px-3 py-2.5 text-xs">
            <div className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-1.5 text-foreground">
                <Users className="size-3.5 shrink-0 text-muted-foreground" />
                <span>
                  {trip.availableSeats}/{trip.capacity} ghế
                </span>
              </div>
              <div className="text-right text-muted-foreground">
                Hàng chờ: <span className="font-medium text-foreground">{trip.waitlistCount}</span>
              </div>
            </div>
            <div
              className="h-1.5 w-full overflow-hidden rounded-full bg-background/80"
              aria-hidden="true"
            >
              <div
                className={cn(
                  'h-full rounded-full transition-all duration-300',
                  isFull ? 'bg-muted-foreground/45' : lowSeats ? 'bg-primary' : 'bg-emerald-500/85',
                )}
                style={{ width: `${bookedRatio}%` }}
              />
            </div>
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border/60 pt-3">
          {hasMyBooking && trip.myBooking ? (
            <div className="flex w-full items-center justify-between gap-2">
              <Badge
                variant={trip.myBooking.status === 'CONFIRMED' ? 'default' : 'secondary'}
                className="gap-1.5 px-2.5 py-1 text-xs"
              >
                <Ticket className="size-3.5" />
                <span>Vé của tôi: {formatMyBookingBadge(trip.myBooking)}</span>
              </Badge>
              <Button type="button" size="sm" variant="outline" disabled>
                Đã có vé
              </Button>
            </div>
          ) : !isOpen ? (
            <Button type="button" size="sm" variant="outline" className="w-full" disabled>
              Không thể đặt ({TRIP_STATUS_LABELS[trip.status]})
            </Button>
          ) : isFull ? (
            <Button
              type="button"
              size="sm"
              variant="secondary"
              className="w-full transition-transform active:scale-[0.98]"
              disabled={isBooking}
              onClick={() => onBook(trip, true)}
            >
              {isBooking ? 'Đang xử lý...' : 'Vào hàng chờ'}
            </Button>
          ) : (
            <Button
              type="button"
              size="sm"
              className="w-full shadow-sm shadow-primary/20 transition-all active:scale-[0.98]"
              disabled={isBooking}
              onClick={() => onBook(trip, false)}
            >
              {isBooking ? 'Đang xử lý...' : 'Đặt chỗ'}
            </Button>
          )}
        </div>
      </CardContent>
    </Card>
  )
}
