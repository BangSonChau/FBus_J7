import { AlertCircle } from 'lucide-react'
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
import { useCancelBooking } from '../hooks/useCancelBooking'
import type { MyBooking } from '../types'

interface CancelBookingDialogProps {
  booking: MyBooking | null
  onOpenChange: (open: boolean) => void
  onCancelled: (booking: MyBooking) => void
}

const TIME_ZONE = 'Asia/Ho_Chi_Minh'
const dateTimeFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: TIME_ZONE,
  weekday: 'short',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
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

  return (
    <Dialog open={booking !== null} onOpenChange={handleOpenChange}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Xác nhận hủy vé</DialogTitle>
          <DialogDescription>
            {booking ? (
              <>
                Chuyến{' '}
                <span className="font-medium text-foreground">
                  {booking.trip.originStop.name} → {booking.trip.destinationStop.name}
                </span>{' '}
                khởi hành lúc{' '}
                <span className="font-medium text-foreground">
                  {dateTimeFormat.format(new Date(booking.trip.departureTime))}
                </span>
                .
              </>
            ) : null}
          </DialogDescription>
        </DialogHeader>

        {booking && (
          <p className="rounded-xl bg-muted/50 px-3 py-2.5 text-sm text-muted-foreground">
            {booking.status === 'CONFIRMED'
              ? 'Sau khi hủy, ghế trống sẽ được tự động nhường cho sinh viên đứng đầu hàng chờ (nếu có).'
              : 'Sau khi hủy, bạn sẽ rời khỏi hàng chờ của chuyến xe này.'}
          </p>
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

        <DialogFooter>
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
