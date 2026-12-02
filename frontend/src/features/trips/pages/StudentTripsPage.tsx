import { useState } from 'react'
import { AlertCircle, Bus, CheckCircle2 } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { getErrorMessage } from '@/shared/errorMessages'
import { TripCard } from '../components/TripCard'
import { TripSearchFiltersBar } from '../components/TripSearchFiltersBar'
import { useActiveStops } from '../hooks/useActiveStops'
import { useBookTrip } from '../hooks/useBookTrip'
import { useSearchTrips } from '../hooks/useSearchTrips'
import {
  formatLocalDateInput,
  type CreateBookingResult,
  type SlotKey,
  type TripDirection,
  type TripSummary,
} from '../types'

interface BookingFeedback {
  result: CreateBookingResult
  trip: TripSummary
}

export function StudentTripsPage() {
  const [date, setDate] = useState(() => formatLocalDateInput(new Date()))
  const [direction, setDirection] = useState<TripDirection | 'ALL'>('ALL')
  const [stopId, setStopId] = useState('ALL')
  const [slotKey, setSlotKey] = useState<SlotKey | 'ALL'>('ALL')
  const [bookingFeedback, setBookingFeedback] = useState<BookingFeedback | null>(null)
  const [bookingError, setBookingError] = useState<unknown>(null)
  const [bookingTripId, setBookingTripId] = useState<string | null>(null)

  const { data: stops = [], isLoading: stopsLoading, error: stopsError } = useActiveStops()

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
    slotKey: slotKey === 'ALL' ? undefined : slotKey,
  })

  // Khi chọn "Tất cả chiều" kèm trạm đón/trả, lọc client-side theo cả điểm đi lẫn điểm đến.
  const trips =
    selectedDirection === undefined && selectedStopId
      ? rawTrips.filter(
          (trip) =>
            trip.originStop.id === selectedStopId || trip.destinationStop.id === selectedStopId,
        )
      : rawTrips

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

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight text-foreground">
          Tra cứu & Đặt chỗ chuyến xe
        </h1>
        <p className="text-sm text-muted-foreground">
          Chọn ngày, chiều di chuyển và điểm đón/trả để xem lịch xe và đặt chỗ nhanh chóng.
        </p>
      </div>

      {bookingFeedback && (
        <div
          role="status"
          className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-border bg-card px-4 py-3 text-sm text-foreground shadow-xs"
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
          className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{getErrorMessage(activeError)}</span>
        </div>
      )}

      <TripSearchFiltersBar
        date={date}
        direction={direction}
        stopId={stopId}
        slotKey={slotKey}
        stops={stops}
        stopsLoading={stopsLoading}
        onDateChange={setDate}
        onDirectionChange={setDirection}
        onStopChange={setStopId}
        onSlotChange={setSlotKey}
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
          <div className="flex flex-col items-center justify-center rounded-xl border border-dashed border-border bg-card px-4 py-12 text-center">
            <div className="mb-3 flex size-10 items-center justify-center rounded-lg bg-muted text-muted-foreground">
              <Bus className="size-5" />
            </div>
            <p className="text-sm font-medium text-foreground">Không có chuyến xe phù hợp</p>
            <p className="mt-1 text-xs text-muted-foreground">
              Thử đổi ngày chạy, chiều di chuyển hoặc điểm đón/trả khác.
            </p>
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            {trips.map((trip) => (
              <TripCard
                key={trip.id}
                trip={trip}
                isBooking={bookingTripId === trip.id}
                onBook={handleBook}
              />
            ))}
          </div>
        )}
      </div>
    </div>
  )
}
