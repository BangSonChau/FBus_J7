import { ArrowRight, Bus, Clock, Ticket, Users } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import {
  BOOKING_STATUS_LABELS,
  DIRECTION_LABELS,
  SLOT_LABELS,
  TRIP_STATUS_LABELS,
  formatTimeVN,
  type MyTripBooking,
  type TripSummary,
} from '../types'

interface TripCardProps {
  trip: TripSummary
  isBooking: boolean
  onBook: (trip: TripSummary, joinWaitlistIfFull: boolean) => void
}

function formatMyBookingBadge(booking: MyTripBooking): string {
  if (booking.status === 'WAITLISTED') {
    return booking.waitlistPosition !== null ? `Đang chờ #${booking.waitlistPosition}` : 'Đang chờ'
  }
  return BOOKING_STATUS_LABELS[booking.status]
}

export function TripCard({ trip, isBooking, onBook }: TripCardProps) {
  const isOpen = trip.status === 'OPEN'
  const hasMyBooking = trip.myBooking !== null
  const isFull = trip.availableSeats <= 0

  return (
    <Card className="border-border/80 shadow-xs transition-shadow hover:shadow-sm">
      <CardContent className="flex h-full flex-col justify-between gap-4 pt-5">
        <div className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-1.5">
              <Badge variant="outline" className="font-mono text-xs">
                {trip.tripCode}
              </Badge>
              <Badge variant="secondary" className="text-xs">
                {SLOT_LABELS[trip.slotKey] ?? trip.slotKey}
              </Badge>
              <Badge variant="outline" className="text-xs">
                {DIRECTION_LABELS[trip.direction]}
              </Badge>
            </div>
            <Badge
              variant={isOpen ? 'default' : 'secondary'}
              className={isOpen ? 'text-xs' : 'text-xs text-muted-foreground'}
            >
              {TRIP_STATUS_LABELS[trip.status]}
            </Badge>
          </div>

          <div className="space-y-1">
            <div className="flex flex-wrap items-center gap-1.5 text-base font-semibold text-foreground">
              <span>{trip.originStop.name}</span>
              <ArrowRight className="size-4 shrink-0 text-primary" />
              <span>{trip.destinationStop.name}</span>
            </div>
            {trip.vehicleLabel && (
              <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                <Bus className="size-3.5 shrink-0" />
                <span>{trip.vehicleLabel}</span>
              </div>
            )}
          </div>

          <div className="grid grid-cols-3 gap-2 rounded-lg bg-muted/50 px-3 py-2 text-xs">
            <div className="flex items-center gap-1.5 text-foreground">
              <Clock className="size-3.5 shrink-0 text-primary" />
              <span className="font-medium">{formatTimeVN(trip.departureTime)}</span>
            </div>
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
              className="w-full"
              disabled={isBooking}
              onClick={() => onBook(trip, true)}
            >
              {isBooking ? 'Đang xử lý...' : 'Vào hàng chờ'}
            </Button>
          ) : (
            <Button
              type="button"
              size="sm"
              className="w-full"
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
