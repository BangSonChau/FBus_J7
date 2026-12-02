import { AlertCircle, AlertTriangle, Bus, CalendarDays, Clock, Info } from 'lucide-react'
import { formatSlotLabel } from '@/features/trips/types'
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
import { useCancelBooking } from '../hooks/useCancelBooking'
import type { MyBooking } from '../types'

interface CancelBookingDialogProps {
  booking: MyBooking | null
  onOpenChange: (open: boolean) => void
  onCancelled: (booking: MyBooking) => void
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

export function CancelBookingDialog({
  booking,
  onOpenChange,
  onCancelled,
}: CancelBookingDialogProps) {
  const cancelBooking = useCancelBooking()

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      cancelBooking.reset()
    }
    onOpenChange(nextOpen)
  }

  function handleConfirm() {
    if (!booking) return
    cancelBooking.mutate(booking.bookingId, {
      onSuccess: () => {
        const cancelled = booking
        handleOpenChange(false)
        onCancelled(cancelled)
      },
    })
  }

  const errorMessage = cancelBooking.error ? getErrorMessage(cancelBooking.error) : null
  const departure = booking ? new Date(booking.trip.departureTime) : null

  return (
    <Dialog open={booking !== null} onOpenChange={handleOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader className="space-y-2 text-left">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
              <AlertTriangle className="size-5" aria-hidden />
            </div>
            <div className="space-y-0.5">
              <DialogTitle className="text-base font-semibold">Xác nhận hủy vé</DialogTitle>
              <DialogDescription className="text-xs">
                Hành động này không thể hoàn tác sau khi xác nhận.
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        {booking && departure && (
          <div className="space-y-3">
            <div className="space-y-2.5 rounded-2xl border border-border/80 bg-card p-3 shadow-xs">
              <div className="flex items-center justify-between gap-2">
                <Badge variant="outline" className="font-mono text-[11px]">
                  {booking.trip.tripCode}
                </Badge>
                <Badge
                  className={cn(
                    'text-[11px] font-medium',
                    booking.status === 'CONFIRMED'
                      ? 'bg-emerald-100 text-emerald-800'
                      : 'bg-amber-100 text-amber-800',
                  )}
                >
                  {booking.status === 'CONFIRMED'
                    ? 'Đã có chỗ'
                    : booking.waitlistPosition != null
                      ? `Đang chờ #${booking.waitlistPosition}`
                      : 'Đang chờ'}
                </Badge>
              </div>

              <div className="flex flex-wrap items-center gap-2 rounded-xl bg-orange-50/60 px-3 py-2 text-sm">
                <span className="flex items-center gap-1.5 font-medium text-foreground">
                  <span className="size-2 shrink-0 rounded-full bg-primary" aria-hidden />
                  <span>{booking.trip.originStop.name}</span>
                </span>
                <span
                  className="flex min-w-6 flex-1 items-center gap-1 text-primary/70"
                  aria-hidden
                >
                  <span className="h-px flex-1 border-t border-dashed border-primary/50" />
                  <Bus className="size-3.5 shrink-0 text-primary" />
                  <span className="h-px flex-1 border-t border-dashed border-primary/50" />
                </span>
                <span className="flex items-center gap-1.5 font-medium text-foreground">
                  <span>{booking.trip.destinationStop.name}</span>
                  <span
                    className="size-2 shrink-0 rounded-full border-2 border-primary bg-background"
                    aria-hidden
                  />
                </span>
              </div>

              <div className="grid grid-cols-1 gap-1.5 rounded-xl bg-muted/45 px-3 py-2 text-xs text-muted-foreground sm:grid-cols-2">
                <div className="flex items-center gap-1.5">
                  <CalendarDays className="size-3.5 shrink-0 text-primary" aria-hidden />
                  <span>{dateFormat.format(departure)}</span>
                </div>
                <div className="flex items-center gap-1.5">
                  <Clock className="size-3.5 shrink-0 text-primary" aria-hidden />
                  <span>
                    {timeFormat.format(departure)} · {formatSlotLabel(booking.trip.slotKey)}
                  </span>
                </div>
              </div>
            </div>

            <div className="flex items-start gap-2.5 rounded-xl border border-amber-200/80 bg-amber-50/70 px-3 py-2.5 text-xs leading-relaxed text-amber-900">
              <Info className="mt-0.5 size-4 shrink-0 text-amber-600" aria-hidden />
              <span>
                {booking.status === 'CONFIRMED'
                  ? 'Sau khi hủy, ghế trống sẽ được tự động nhường cho sinh viên đứng đầu hàng chờ (nếu có).'
                  : 'Sau khi hủy, bạn sẽ rời khỏi hàng chờ của chuyến xe này và không giữ vị trí nữa.'}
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
            disabled={cancelBooking.isPending}
          >
            Giữ lại vé
          </Button>
          <Button
            type="button"
            variant="destructive"
            onClick={handleConfirm}
            disabled={cancelBooking.isPending}
          >
            {cancelBooking.isPending ? 'Đang hủy...' : 'Xác nhận hủy vé'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
