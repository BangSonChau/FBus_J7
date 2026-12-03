import { Clock, MapPin, Navigation } from 'lucide-react'
import { RouteMap, type MapStop } from '@/shared/components/RouteMap'
import { Button } from '@/shared/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/shared/components/ui/dialog'
import { formatTimeVN, type StopRoute, type TripSummary } from '../types'

interface TripRouteDialogProps {
  trip: TripSummary | null
  stops: MapStop[]
  route: StopRoute | null
  onOpenChange: (open: boolean) => void
}

function formatDistanceKm(meters: number): string {
  return `${(meters / 1000).toFixed(1)} km`
}

function formatDurationMinutes(seconds: number): string {
  const minutes = Math.max(1, Math.round(seconds / 60))
  return `${minutes} phút`
}

export function TripRouteDialog({ trip, stops, route, onOpenChange }: TripRouteDialogProps) {
  const highlightStopId =
    trip?.direction === 'TO_CAMPUS' ? trip.originStop.id : trip?.destinationStop.id

  return (
    <Dialog open={trip !== null && route !== null} onOpenChange={onOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-xl">
        <DialogHeader className="space-y-1.5 text-left">
          <div className="flex items-center gap-2.5">
            <div className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-primary/10 text-primary">
              <Navigation className="size-4" aria-hidden />
            </div>
            <div>
              <DialogTitle className="text-base font-semibold">
                {trip ? `${trip.originStop.name} → ${trip.destinationStop.name}` : 'Tuyến đường'}
              </DialogTitle>
              <DialogDescription className="text-xs">
                {trip ? `${trip.tripCode} · Khởi hành ${formatTimeVN(trip.departureTime)}` : null}
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        {route && (
          <div className="space-y-3">
            <div className="flex flex-wrap items-center gap-3 rounded-xl bg-muted/50 px-3 py-2 text-xs">
              <span className="inline-flex items-center gap-1.5 text-foreground">
                <MapPin className="size-3.5 text-primary" aria-hidden />
                Quãng đường: <strong>{formatDistanceKm(route.distanceMeters)}</strong>
              </span>
              <span className="inline-flex items-center gap-1.5 text-foreground">
                <Clock className="size-3.5 text-primary" aria-hidden />
                Thời gian dự kiến: <strong>{formatDurationMinutes(route.durationSeconds)}</strong>
              </span>
              {trip?.estimatedArrivalTime && (
                <span className="text-muted-foreground">
                  (Dự kiến đến <strong>{formatTimeVN(trip.estimatedArrivalTime)}</strong>)
                </span>
              )}
            </div>

            <RouteMap stops={stops} routes={[route]} highlightStopId={highlightStopId} />
          </div>
        )}

        <DialogFooter>
          <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
            Đóng
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
