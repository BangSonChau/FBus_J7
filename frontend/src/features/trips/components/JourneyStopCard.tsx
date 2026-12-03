import type { LatLng } from '../journey'
import { formatTimeVN, type TripDirection, type TripSummary } from '../types'
import { TransitEmbed } from './TransitEmbed'
import { TripCard } from './TripCard'

interface JourneyStopCardProps {
  stopName: string
  distanceKm: number
  direction: TripDirection
  trip: TripSummary | null
  loading: boolean
  origin: LatLng
  destination: LatLng
  isBooking: boolean
  onBook: (trip: TripSummary, joinWaitlistIfFull: boolean) => void
}

/** Một trạm gợi ý: chuyến F-Bus sớm nhất còn đặt được và phần đi công cộng giữa trạm với nhà. */
export function JourneyStopCard({
  stopName,
  distanceKm,
  direction,
  trip,
  loading,
  origin,
  destination,
  isBooking,
  onBook,
}: JourneyStopCardProps) {
  return (
    <section data-testid="journey-stop-card" className="space-y-3">
      <div>
        <h3 className="text-base font-semibold text-foreground">{stopName}</h3>
        <p className="text-xs text-muted-foreground">
          Cách nhà bạn khoảng {distanceKm.toFixed(1).replace('.', ',')} km (đường chim bay)
        </p>
      </div>

      {loading ? (
        <p className="text-sm text-muted-foreground">Đang tìm chuyến…</p>
      ) : trip ? (
        <div className="space-y-2">
          {direction === 'FROM_CAMPUS' && trip.estimatedArrivalTime && (
            <p className="text-xs font-medium text-muted-foreground">
              Dự kiến tới trạm {formatTimeVN(trip.estimatedArrivalTime)}
            </p>
          )}
          <TripCard trip={trip} isBooking={isBooking} onBook={onBook} />
        </div>
      ) : (
        <p className="rounded-xl border border-dashed border-border bg-muted/30 px-3 py-4 text-sm text-muted-foreground">
          Chưa có chuyến F-Bus phù hợp
        </p>
      )}

      <TransitEmbed
        origin={origin}
        destination={destination}
        label={`Đường đi công cộng giữa ${stopName} và nhà bạn`}
      />
    </section>
  )
}
