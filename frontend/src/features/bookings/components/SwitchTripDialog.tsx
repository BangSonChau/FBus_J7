import { useState } from 'react'
import { AlertCircle, ArrowLeftRight, Bus, Clock, Info, Loader2, Users } from 'lucide-react'
import { useSearchTrips } from '@/features/trips/hooks/useSearchTrips'
import { formatSlotLabel, formatTimeVN, type TripDirection } from '@/features/trips/types'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/shared/components/ui/dialog'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import { useSwitchTrip } from '../hooks/useSwitchTrip'
import type { MyBooking } from '../types'

interface SwitchTripDialogProps {
  booking: MyBooking | null
  onOpenChange: (open: boolean) => void
  onSwitched: (booking: MyBooking, targetTripCode: string) => void
}

export function SwitchTripDialog({ booking, onOpenChange, onSwitched }: SwitchTripDialogProps) {
  const [selectedTripId, setSelectedTripId] = useState<string>('')
  const switchTrip = useSwitchTrip()

  const {
    data: trips = [],
    isLoading: tripsLoading,
    error: tripsError,
  } = useSearchTrips({
    date: booking?.trip.serviceDate ?? '',
    direction: booking ? (booking.trip.direction as unknown as TripDirection) : undefined,
    slotKey: booking?.trip.slotKey,
  })

  const candidateTrips = booking
    ? trips.filter(
        (trip) => trip.id !== booking.trip.id && trip.status === 'OPEN' && trip.availableSeats > 0,
      )
    : []

  const effectiveSelectedId = candidateTrips.some((t) => t.id === selectedTripId)
    ? selectedTripId
    : (candidateTrips[0]?.id ?? '')

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      setSelectedTripId('')
      switchTrip.reset()
    }
    onOpenChange(nextOpen)
  }

  function handleConfirm() {
    if (!booking || !effectiveSelectedId) return
    const targetTrip = candidateTrips.find((t) => t.id === effectiveSelectedId)
    switchTrip.mutate(
      { bookingId: booking.bookingId, targetTripId: effectiveSelectedId },
      {
        onSuccess: () => {
          const switched = booking
          handleOpenChange(false)
          onSwitched(switched, targetTrip?.tripCode ?? '')
        },
      },
    )
  }

  const errorMessage = switchTrip.error
    ? getErrorMessage(switchTrip.error)
    : tripsError
      ? getErrorMessage(tripsError)
      : null

  return (
    <Dialog open={booking !== null} onOpenChange={handleOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-lg">
        <DialogHeader className="space-y-2 text-left">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
              <ArrowLeftRight className="size-5" aria-hidden />
            </div>
            <div className="space-y-0.5">
              <DialogTitle className="text-base font-semibold">
                Đổi chuyến cùng khung giờ
              </DialogTitle>
              <DialogDescription className="text-xs">
                {booking
                  ? `${formatSlotLabel(booking.trip.slotKey)} · Ngày ${booking.trip.serviceDate}`
                  : null}
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        {booking && (
          <div className="space-y-3">
            <div className="rounded-xl bg-orange-50/60 px-3 py-2 text-xs text-muted-foreground">
              <span className="font-medium text-foreground">Chuyến hiện tại: </span>
              <span>
                {booking.trip.originStop.name} → {booking.trip.destinationStop.name} (
                {formatTimeVN(booking.trip.departureTime)})
              </span>
            </div>

            <div className="space-y-2">
              <p className="text-xs font-medium text-foreground">Chọn chuyến mới còn ghế trống</p>

              {tripsLoading ? (
                <div className="flex items-center justify-center gap-2 rounded-xl border border-border/80 py-6 text-xs text-muted-foreground">
                  <Loader2 className="size-4 animate-spin" aria-hidden />
                  <span>Đang tải các chuyến cùng khung giờ...</span>
                </div>
              ) : candidateTrips.length === 0 ? (
                <div className="rounded-xl border border-dashed border-border px-4 py-6 text-center text-xs text-muted-foreground">
                  Hiện chưa có chuyến khác còn ghế trống trong cùng khung giờ và chiều đi.
                </div>
              ) : (
                <div
                  role="radiogroup"
                  aria-label="Danh sách chuyến có thể đổi"
                  className="max-h-60 space-y-2 overflow-y-auto pr-1"
                >
                  {candidateTrips.map((trip) => {
                    const selected = trip.id === effectiveSelectedId
                    return (
                      <button
                        key={trip.id}
                        type="button"
                        role="radio"
                        aria-checked={selected}
                        onClick={() => {
                          setSelectedTripId(trip.id)
                          if (switchTrip.error) switchTrip.reset()
                        }}
                        className={cn(
                          'w-full rounded-xl border p-3 text-left transition-all outline-none focus-visible:ring-3 focus-visible:ring-ring/50',
                          selected
                            ? 'border-primary bg-orange-50/50 shadow-xs'
                            : 'border-border/80 bg-card hover:border-primary/40',
                        )}
                      >
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <Badge variant="outline" className="font-mono text-[11px]">
                            {trip.tripCode}
                          </Badge>
                          <span className="inline-flex items-center gap-1 text-xs font-medium text-emerald-700">
                            <Users className="size-3.5" aria-hidden />
                            {trip.availableSeats}/{trip.capacity} ghế trống
                          </span>
                        </div>

                        <div className="mt-2 flex items-center gap-1.5 text-sm font-medium text-foreground">
                          <Bus className="size-3.5 shrink-0 text-primary" aria-hidden />
                          <span>
                            {trip.originStop.name} → {trip.destinationStop.name}
                          </span>
                        </div>

                        <div className="mt-1 flex flex-wrap items-center gap-3 text-xs text-muted-foreground">
                          <span className="inline-flex items-center gap-1">
                            <Clock className="size-3.5 text-primary" aria-hidden />
                            {formatTimeVN(trip.departureTime)}
                          </span>
                          {trip.vehicleLabel && <span>{trip.vehicleLabel}</span>}
                        </div>
                      </button>
                    )
                  })}
                </div>
              )}
            </div>

            <div className="flex items-start gap-2.5 rounded-xl border border-amber-200/80 bg-amber-50/70 px-3 py-2.5 text-xs leading-relaxed text-amber-900">
              <Info className="mt-0.5 size-4 shrink-0 text-amber-600" aria-hidden />
              <span>
                Chỉ hỗ trợ đổi sang chuyến còn ghế trống. Nếu chuyến mới vừa hết chỗ, vé hiện tại
                của bạn vẫn được giữ nguyên.
              </span>
            </div>
          </div>
        )}

        {errorMessage && (
          <div
            role="alert"
            className="flex items-start gap-2 rounded-xl border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
            <span>{errorMessage}</span>
          </div>
        )}

        <DialogFooter className="gap-2 sm:gap-2">
          <Button
            type="button"
            variant="outline"
            onClick={() => handleOpenChange(false)}
            disabled={switchTrip.isPending}
          >
            Hủy bỏ
          </Button>
          <Button
            type="button"
            onClick={handleConfirm}
            disabled={!effectiveSelectedId || switchTrip.isPending}
          >
            {switchTrip.isPending ? 'Đang đổi chuyến...' : 'Xác nhận đổi chuyến'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
