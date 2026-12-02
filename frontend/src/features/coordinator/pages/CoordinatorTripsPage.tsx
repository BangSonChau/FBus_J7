import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AlertCircle, Bus, CalendarDays, ChevronRight, Clock, Loader2, Users } from 'lucide-react'
import { useTripsByDate } from '@/features/trips/hooks/useTripsByDate'
import {
  DIRECTION_LABELS,
  TRIP_STATUS_LABELS,
  formatLocalDateInput,
  formatTimeVN,
  getTomorrowDateInput,
} from '@/features/trips/types'
import { CuteBusIllustration } from '@/shared/components/CuteBusIllustration'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'

export function CoordinatorTripsPage() {
  const [todayDate] = useState(() => formatLocalDateInput(new Date()))
  const [tomorrowDate] = useState(getTomorrowDateInput)
  const [selectedDate, setSelectedDate] = useState(todayDate)

  const { data: trips = [], isLoading, error } = useTripsByDate(selectedDate)

  return (
    <section className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight text-foreground">
            Điều phối chuyến xe
          </h1>
          <p className="text-sm text-muted-foreground">
            Chọn ngày chạy để xem danh sách chuyến và danh sách hành khách tại trạm đón.
          </p>
        </div>

        <div className="flex flex-wrap items-end gap-2">
          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2">
              <Label htmlFor="coordinator-date" className="text-xs">
                Ngày chạy
              </Label>
              <div className="flex items-center gap-1">
                <button
                  type="button"
                  onClick={() => setSelectedDate(todayDate)}
                  className={cn(
                    'rounded-md px-1.5 py-0.5 text-[11px] font-medium transition-colors',
                    selectedDate === todayDate
                      ? 'bg-primary text-primary-foreground'
                      : 'bg-muted text-muted-foreground hover:text-foreground',
                  )}
                >
                  Hôm nay
                </button>
                <button
                  type="button"
                  onClick={() => setSelectedDate(tomorrowDate)}
                  className={cn(
                    'rounded-md px-1.5 py-0.5 text-[11px] font-medium transition-colors',
                    selectedDate === tomorrowDate
                      ? 'bg-primary text-primary-foreground'
                      : 'bg-muted text-muted-foreground hover:text-foreground',
                  )}
                >
                  Ngày mai
                </button>
              </div>
            </div>
            <div className="relative">
              <CalendarDays
                className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
                aria-hidden
              />
              <Input
                id="coordinator-date"
                type="date"
                value={selectedDate}
                onChange={(event) => setSelectedDate(event.target.value)}
                className="h-9 w-44 pl-8"
              />
            </div>
          </div>
        </div>
      </div>

      {error && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
          <span>{getErrorMessage(error)}</span>
        </div>
      )}

      {isLoading ? (
        <div className="flex items-center justify-center gap-2 rounded-2xl border border-border/80 bg-card px-4 py-12 text-sm text-muted-foreground">
          <Loader2 className="size-5 animate-spin" aria-label="Đang tải" />
          <span>Đang tải danh sách chuyến...</span>
        </div>
      ) : trips.length === 0 ? (
        <div className="flex flex-col items-center rounded-2xl border border-dashed border-primary/30 bg-card px-6 py-12 text-center shadow-xs">
          <CuteBusIllustration className="mb-3" />
          <p className="text-sm font-medium text-foreground">
            Không có chuyến xe nào trong ngày này
          </p>
          <p className="mt-1 text-xs text-muted-foreground">
            Thử chọn ngày khác để xem lịch chuyến.
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          {trips.map((trip) => {
            const isOpen = trip.status === 'OPEN'
            return (
              <Card
                key={trip.id}
                className="rounded-2xl border-border/80 shadow-xs transition-all duration-200 hover:border-primary/40 hover:shadow-md"
              >
                <CardContent className="flex h-full flex-col justify-between gap-4 pt-5">
                  <div className="space-y-3">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="space-y-1">
                        <div className="flex items-center gap-2">
                          <Clock className="size-5 shrink-0 text-primary" aria-hidden />
                          <span className="text-2xl leading-none font-bold tracking-tight text-foreground tabular-nums">
                            {formatTimeVN(trip.departureTime)}
                          </span>
                        </div>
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

                    <div className="space-y-1 rounded-xl bg-orange-50/55 px-3 py-2.5">
                      <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
                        <span className="flex items-center gap-1.5">
                          <span className="size-2 shrink-0 rounded-full bg-primary" aria-hidden />
                          <span>{trip.originStop.name}</span>
                        </span>
                        <span
                          className="flex min-w-6 flex-1 items-center gap-1 text-primary/70"
                          aria-hidden
                        >
                          <span className="h-px flex-1 border-t border-dashed border-primary/50" />
                          <Bus className="size-3.5 shrink-0 text-primary" />
                          <span className="h-px flex-1 border-t border-dashed border-primary/50" />
                        </span>
                        <span className="flex items-center gap-1.5 text-right">
                          <span>{trip.destinationStop.name}</span>
                          <span
                            className="size-2 shrink-0 rounded-full border-2 border-primary bg-background"
                            aria-hidden
                          />
                        </span>
                      </div>
                      {trip.vehicleLabel && (
                        <p className="text-xs text-muted-foreground">{trip.vehicleLabel}</p>
                      )}
                    </div>
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border/60 pt-3">
                    <div className="flex items-center gap-3 text-xs text-muted-foreground">
                      <span className="inline-flex items-center gap-1 text-foreground">
                        <Users className="size-3.5 text-muted-foreground" aria-hidden />
                        {trip.availableSeats}/{trip.capacity} ghế trống
                      </span>
                      <span>Chờ: {trip.waitlistCount}</span>
                    </div>
                    <Button asChild size="sm" variant="outline">
                      <Link to={`/coordinator/trips/${trip.id}`}>
                        <span>Xem danh sách</span>
                        <ChevronRight className="size-4" aria-hidden />
                      </Link>
                    </Button>
                  </div>
                </CardContent>
              </Card>
            )
          })}
        </div>
      )}
    </section>
  )
}
