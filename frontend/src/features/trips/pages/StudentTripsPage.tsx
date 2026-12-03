import { useState } from 'react'
import { AlertCircle, CheckCircle2 } from 'lucide-react'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { CuteBusIllustration } from '@/shared/components/CuteBusIllustration'
import type { MapStop } from '@/shared/components/RouteMap'
import { Badge } from '@/shared/components/ui/badge'
import { getErrorMessage } from '@/shared/errorMessages'
import { TripCard } from '../components/TripCard'
import { TripRouteDialog } from '../components/TripRouteDialog'
import { TripSearchFiltersBar } from '../components/TripSearchFiltersBar'
import { useActiveStops } from '../hooks/useActiveStops'
import { useBookTrip } from '../hooks/useBookTrip'
import { useSearchTrips } from '../hooks/useSearchTrips'
import { useStopRoutes } from '../hooks/useStopRoutes'
import {
  extractDepartureTimes,
  formatLocalDateInput,
  formatTimeVN,
  type CreateBookingResult,
  type TripDirection,
  type TripSummary,
} from '../types'

interface BookingFeedback {
  result: CreateBookingResult
  trip: TripSummary
}

export function StudentTripsPage() {
  const { user } = useAuth()
  const [date, setDate] = useState(() => formatLocalDateInput(new Date()))
  const [direction, setDirection] = useState<TripDirection | 'ALL'>('ALL')
  const [stopId, setStopId] = useState('ALL')
  const [departureTime, setDepartureTime] = useState<string | 'ALL'>('ALL')
  const [bookingFeedback, setBookingFeedback] = useState<BookingFeedback | null>(null)
  const [bookingError, setBookingError] = useState<unknown>(null)
  const [bookingTripId, setBookingTripId] = useState<string | null>(null)
  const [routeDialogTrip, setRouteDialogTrip] = useState<TripSummary | null>(null)

  const { data: stops = [], isLoading: stopsLoading, error: stopsError } = useActiveStops()
  const { data: stopRoutes = [] } = useStopRoutes()

  const mapStopById = new Map<string, MapStop>()
  for (const stop of stops) {
    const lat = stop.latitude === null || stop.latitude === undefined ? NaN : Number(stop.latitude)
    const lng =
      stop.longitude === null || stop.longitude === undefined ? NaN : Number(stop.longitude)
    if (Number.isFinite(lat) && Number.isFinite(lng)) {
      mapStopById.set(stop.id, {
        id: stop.id,
        name: stop.name,
        latitude: lat,
        longitude: lng,
        isCampus: stop.isCampus,
      })
    }
  }
  const routeByStopId = new Map(stopRoutes.map((route) => [route.stopId, route]))
  const hasCampusCoords = Array.from(mapStopById.values()).some((stop) => stop.isCampus)

  const selectedDirection = direction === 'ALL' ? undefined : direction
  const selectedStopId = stopId === 'ALL' ? undefined : stopId

  const {
    data: rawTrips = [],
    isLoading: tripsLoading,
    error: tripsError,
  } = useSearchTrips({
    date,
    direction: selectedDirection,
    originStopId: selectedDirection === 'TO_CAMPUS' ? selectedStopId : undefined,
    destinationStopId: selectedDirection === 'FROM_CAMPUS' ? selectedStopId : undefined,
  })

  // Khi chọn "Tất cả chiều" kèm trạm đón/trả, lọc client-side theo cả điểm đi lẫn điểm đến.
  const baseTrips =
    selectedDirection === undefined && selectedStopId
      ? rawTrips.filter(
          (trip) =>
            trip.originStop.id === selectedStopId || trip.destinationStop.id === selectedStopId,
        )
      : rawTrips

  const departureTimes = extractDepartureTimes(baseTrips)
  const effectiveDepartureTime =
    departureTime !== 'ALL' && departureTimes.includes(departureTime) ? departureTime : 'ALL'
  const trips =
    effectiveDepartureTime === 'ALL'
      ? baseTrips
      : baseTrips.filter((trip) => formatTimeVN(trip.departureTime) === effectiveDepartureTime)

  const bookTripMutation = useBookTrip()

  async function handleBook(trip: TripSummary, joinWaitlistIfFull: boolean) {
    setBookingFeedback(null)
    setBookingError(null)
    setBookingTripId(trip.id)
    try {
      const result = await bookTripMutation.mutateAsync({
        tripId: trip.id,
        joinWaitlistIfFull,
      })
      setBookingFeedback({ result, trip })
    } catch (error) {
      setBookingError(error)
    } finally {
      setBookingTripId(null)
    }
  }

  const loadError = stopsError ?? tripsError
  const activeError = bookingError ?? loadError

  function handleResetFilters() {
    setDirection('ALL')
    setStopId('ALL')
    setDepartureTime('ALL')
  }

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight text-foreground">
          Tra cứu & Đặt chỗ chuyến xe
        </h1>
        <p className="text-sm text-muted-foreground">
          {user?.fullName
            ? `Chào ${user.fullName}, chọn chuyến xe phù hợp cho lịch trình của bạn nhé.`
            : 'Chọn ngày, chiều di chuyển và điểm đón/trả để xem lịch xe và đặt chỗ nhanh chóng.'}
        </p>
      </div>

      {bookingFeedback && (
        <div
          role="status"
          className="animate-in fade-in slide-in-from-top-2 flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-primary/25 bg-orange-50/70 px-4 py-3 text-sm text-foreground shadow-xs duration-200"
        >
          <div className="flex items-center gap-2.5">
            <CheckCircle2 className="size-4 shrink-0 text-primary" />
            <span>
              {bookingFeedback.result.status === 'CONFIRMED'
                ? 'Đã có chỗ'
                : `Đang chờ #${bookingFeedback.result.waitlistPosition ?? ''}`}{' '}
              · {bookingFeedback.trip.originStop.name} → {bookingFeedback.trip.destinationStop.name}
            </span>
          </div>
          <Badge variant="secondary" className="font-mono text-xs">
            {bookingFeedback.trip.tripCode}
          </Badge>
        </div>
      )}

      {activeError !== null && activeError !== undefined && (
        <div
          role="alert"
          className="animate-in fade-in slide-in-from-top-2 flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive duration-200"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{getErrorMessage(activeError)}</span>
        </div>
      )}

      <TripSearchFiltersBar
        date={date}
        direction={direction}
        stopId={stopId}
        departureTime={effectiveDepartureTime}
        departureTimes={departureTimes}
        stops={stops}
        stopsLoading={stopsLoading}
        onDateChange={setDate}
        onDirectionChange={setDirection}
        onStopChange={setStopId}
        onDepartureTimeChange={setDepartureTime}
        onResetFilters={handleResetFilters}
      />

      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-base font-semibold text-foreground">Danh sách chuyến xe</h2>
          <Badge variant="outline">{trips.length} chuyến</Badge>
        </div>

        {tripsLoading ? (
          <div className="rounded-xl border border-border bg-card px-4 py-10 text-center text-sm text-muted-foreground">
            Đang tải danh sách chuyến xe...
          </div>
        ) : trips.length === 0 ? (
          <div className="flex flex-col items-center justify-center rounded-2xl border border-dashed border-primary/30 bg-card px-4 py-12 text-center shadow-xs">
            <CuteBusIllustration className="mb-3" />
            <p className="text-sm font-medium text-foreground">Không có chuyến xe phù hợp</p>
            <p className="mt-1 text-xs text-muted-foreground">
              Thử đổi ngày chạy, chiều di chuyển hoặc điểm đón/trả khác.
            </p>
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            {trips.map((trip) => {
              const pickupStopId =
                trip.direction === 'TO_CAMPUS' ? trip.originStop.id : trip.destinationStop.id
              const canViewRoute = Boolean(
                trip.estimatedArrivalTime &&
                hasCampusCoords &&
                mapStopById.has(pickupStopId) &&
                routeByStopId.has(pickupStopId),
              )
              return (
                <TripCard
                  key={trip.id}
                  trip={trip}
                  isBooking={bookingTripId === trip.id}
                  canViewRoute={canViewRoute}
                  onBook={handleBook}
                  onViewRoute={setRouteDialogTrip}
                />
              )
            })}
          </div>
        )}
      </div>

      <TripRouteDialog
        trip={routeDialogTrip}
        stops={
          routeDialogTrip
            ? [
                mapStopById.get(routeDialogTrip.originStop.id),
                mapStopById.get(routeDialogTrip.destinationStop.id),
              ].filter((s): s is MapStop => s !== undefined)
            : []
        }
        route={
          routeDialogTrip
            ? (routeByStopId.get(
                routeDialogTrip.direction === 'TO_CAMPUS'
                  ? routeDialogTrip.originStop.id
                  : routeDialogTrip.destinationStop.id,
              ) ?? null)
            : null
        }
        onOpenChange={(open) => {
          if (!open) setRouteDialogTrip(null)
        }}
      />
    </div>
  )
}
