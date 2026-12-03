import { useState } from 'react'
import { AlertCircle, CheckCircle2, ExternalLink } from 'lucide-react'
import { CoordinatePickerMap } from '@/shared/components/CoordinatePickerMap'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import { getErrorMessage } from '@/shared/errorMessages'
import { JourneyStopCard } from '../components/JourneyStopCard'
import { useActiveStops } from '../hooks/useActiveStops'
import { useBookTrip } from '../hooks/useBookTrip'
import { useJourneyTrips } from '../hooks/useJourneyTrips'
import {
  buildTransitLink,
  isFarFromStops,
  nearestStops,
  pickJourneyTrip,
  toVnDate,
  type LatLng,
} from '../journey'
import {
  DIRECTION_LABELS,
  formatLocalDateInput,
  formatTimeVN,
  type CreateBookingResult,
  type StopItem,
  type TripDirection,
  type TripSummary,
} from '../types'

interface StopPoint extends LatLng {
  id: string
  name: string
}

interface BookingFeedback {
  result: CreateBookingResult
  trip: TripSummary
}

const DIRECTION_OPTIONS: Array<{ value: TripDirection; label: string }> = [
  { value: 'FROM_CAMPUS', label: 'Từ trường về nhà' },
  { value: 'TO_CAMPUS', label: 'Từ nhà đến trường' },
]

function toStopPoint(stop: StopItem): StopPoint | null {
  if (stop.latitude === null || stop.latitude === undefined) return null
  if (stop.longitude === null || stop.longitude === undefined) return null
  const latitude = Number(stop.latitude)
  const longitude = Number(stop.longitude)
  if (!Number.isFinite(latitude) || !Number.isFinite(longitude)) return null
  return { id: stop.id, name: stop.name, latitude, longitude }
}

export function JourneyPage() {
  const { data: stops = [], isLoading: stopsLoading, error: stopsError } = useActiveStops()
  const [direction, setDirection] = useState<TripDirection>('FROM_CAMPUS')
  const [date, setDate] = useState(() => formatLocalDateInput(new Date()))
  const [time, setTime] = useState(() => formatTimeVN(new Date().toISOString()))
  // Điểm nhà chỉ nằm trong bộ nhớ trang này: không lưu, không gửi lên backend.
  const [home, setHome] = useState<LatLng | null>(null)
  // Mốc "bây giờ" dùng cho luật khóa T-12h; làm mới mỗi khi sinh viên đổi lựa chọn (không gọi Date trong lúc render).
  const [now, setNow] = useState(() => new Date())
  const [bookingFeedback, setBookingFeedback] = useState<BookingFeedback | null>(null)
  const [bookingError, setBookingError] = useState<unknown>(null)
  const [bookingTripId, setBookingTripId] = useState<string | null>(null)

  const activeStops = stops.filter((stop) => stop.isActive)
  const pickupPoints = activeStops
    .filter((stop) => !stop.isCampus)
    .map(toStopPoint)
    .filter((point): point is StopPoint => point !== null)
  const campusPoint = activeStops
    .filter((stop) => stop.isCampus)
    .map(toStopPoint)
    .find((point): point is StopPoint => point !== null)

  const nearest = home ? nearestStops(home, pickupPoints) : []
  const tripQueries = useJourneyTrips({
    date,
    direction,
    stopIds: nearest.map((entry) => entry.stop.id),
  })
  const bookTripMutation = useBookTrip()

  async function handleBook(trip: TripSummary, joinWaitlistIfFull: boolean) {
    setBookingFeedback(null)
    setBookingError(null)
    setBookingTripId(trip.id)
    try {
      const result = await bookTripMutation.mutateAsync({ tripId: trip.id, joinWaitlistIfFull })
      setBookingFeedback({ result, trip })
    } catch (error) {
      setBookingError(error)
    } finally {
      setBookingTripId(null)
    }
  }

  const loadError = stopsError ?? tripQueries.find((query) => query.error)?.error
  const activeError = bookingError ?? loadError
  const notBefore = toVnDate(date, time || '00:00')
  const isFar = nearest.length > 0 && isFarFromStops(nearest[0].distanceKm)

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight text-foreground">Gợi ý hành trình</h1>
        <p className="text-sm text-muted-foreground">
          Chọn điểm nhà trên bản đồ, hệ thống gợi ý chuyến F-Bus ở hai trạm gần nhà nhất. Phần xe
          buýt/metro xem bằng Google Maps.
        </p>
      </div>

      {bookingFeedback && (
        <div
          role="status"
          className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-primary/25 bg-orange-50/70 px-4 py-3 text-sm text-foreground shadow-xs"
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
          className="flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{getErrorMessage(activeError)}</span>
        </div>
      )}

      <div className="flex flex-wrap items-end gap-4">
        <div className="space-y-1.5">
          <span className="text-sm font-medium text-foreground">Chiều đi</span>
          <div className="flex gap-2">
            {DIRECTION_OPTIONS.map((option) => (
              <Button
                key={option.value}
                type="button"
                size="sm"
                variant={direction === option.value ? 'default' : 'outline'}
                aria-pressed={direction === option.value}
                onClick={() => {
                  setDirection(option.value)
                  setNow(new Date())
                }}
              >
                {option.label}
              </Button>
            ))}
          </div>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="journey-date">Ngày chạy</Label>
          <Input
            id="journey-date"
            type="date"
            value={date}
            onChange={(event) => {
              setDate(event.target.value)
              setNow(new Date())
            }}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="journey-time">Đi từ lúc</Label>
          <Input
            id="journey-time"
            type="time"
            value={time}
            onChange={(event) => {
              setTime(event.target.value)
              setNow(new Date())
            }}
          />
        </div>
      </div>

      {stopsLoading ? (
        <p className="text-sm text-muted-foreground">Đang tải danh sách trạm…</p>
      ) : pickupPoints.length === 0 ? (
        <p className="rounded-xl border border-dashed border-border bg-muted/30 px-4 py-6 text-sm text-muted-foreground">
          Chưa có trạm nào có tọa độ. Vui lòng nhờ Admin nhập tọa độ trạm để dùng tính năng này.
        </p>
      ) : (
        <div className="space-y-2">
          <p className="text-sm text-muted-foreground">
            {home
              ? `${DIRECTION_LABELS[direction]}: kéo ghim để đổi vị trí nhà.`
              : 'Bấm vào bản đồ để chọn điểm nhà của bạn'}
          </p>
          <CoordinatePickerMap
            latitude={home?.latitude}
            longitude={home?.longitude}
            referenceStops={pickupPoints}
            onPick={(latitude, longitude) => {
              setHome({ latitude, longitude })
              setNow(new Date())
            }}
            className="h-80"
          />
        </div>
      )}

      {home && (
        <div className="space-y-5">
          {isFar && (
            <p className="rounded-xl border border-amber-300/60 bg-amber-50 px-3 py-2 text-sm text-amber-900">
              Điểm này khá xa các trạm. Kết quả bên dưới là hai trạm gần nhất.
            </p>
          )}

          <div className="grid grid-cols-1 gap-6 md:grid-cols-2">
            {nearest.map((entry, index) => {
              const query = tripQueries[index]
              const trip = query?.data ? pickJourneyTrip(query.data, now, notBefore) : null
              return (
                <JourneyStopCard
                  key={entry.stop.id}
                  stopName={entry.stop.name}
                  distanceKm={entry.distanceKm}
                  direction={direction}
                  trip={trip}
                  loading={query?.isLoading ?? false}
                  origin={direction === 'FROM_CAMPUS' ? entry.stop : home}
                  destination={direction === 'FROM_CAMPUS' ? home : entry.stop}
                  isBooking={trip !== null && bookingTripId === trip.id}
                  onBook={handleBook}
                />
              )
            })}
          </div>

          {campusPoint && (
            <a
              href={
                direction === 'FROM_CAMPUS'
                  ? buildTransitLink(campusPoint, home)
                  : buildTransitLink(home, campusPoint)
              }
              target="_blank"
              rel="noopener noreferrer"
              className="inline-flex items-center gap-1.5 text-sm font-medium text-primary underline-offset-2 hover:underline"
            >
              Không dùng F-Bus: mở Google Maps{' '}
              {direction === 'FROM_CAMPUS' ? 'từ trường về nhà' : 'từ nhà đến trường'}
              <ExternalLink className="size-3.5" aria-hidden="true" />
            </a>
          )}
        </div>
      )}
    </div>
  )
}
