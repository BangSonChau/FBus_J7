import { useState, type FormEvent } from 'react'
import { AlertCircle, Clock } from 'lucide-react'
import { Button } from '@/shared/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/shared/components/ui/dialog'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import { getErrorMessage } from '@/shared/errorMessages'
import { useRescheduleTrip } from '../hooks/useRescheduleTrip'
import { SLOT_OPTIONS, formatTimeVN, getDepartureWindow, type TripSummary } from '../types'

interface RescheduleTripDialogProps {
  trip: TripSummary | null
  onOpenChange: (open: boolean) => void
  onRescheduled: (trip: TripSummary) => void
}

export function RescheduleTripDialog({
  trip,
  onOpenChange,
  onRescheduled,
}: RescheduleTripDialogProps) {
  const [departureClock, setDepartureClock] = useState('')
  const [reason, setReason] = useState('')
  const [clientError, setClientError] = useState<string | null>(null)
  const rescheduleTrip = useRescheduleTrip()

  const slotOption = trip ? SLOT_OPTIONS.find((item) => item.value === trip.slotKey) : undefined
  const allowedWindow = trip && slotOption ? getDepartureWindow(slotOption, trip.direction) : null

  const effectiveClock = departureClock || (trip ? formatTimeVN(trip.departureTime) : '')

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      setDepartureClock('')
      setReason('')
      setClientError(null)
      rescheduleTrip.reset()
    }
    onOpenChange(nextOpen)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!trip) return

    if (!effectiveClock) {
      setClientError('Vui lòng chọn giờ khởi hành mới.')
      return
    }

    if (
      allowedWindow &&
      (effectiveClock < allowedWindow.from || effectiveClock > allowedWindow.to)
    ) {
      setClientError(
        `Giờ khởi hành mới phải nằm trong khung ${allowedWindow.from} – ${allowedWindow.to}.`,
      )
      return
    }

    const trimmedReason = reason.trim()
    if (!trimmedReason) {
      setClientError('Vui lòng nhập lý do đổi giờ.')
      return
    }

    setClientError(null)
    const nextDepartureIso = new Date(
      `${trip.serviceDate}T${effectiveClock}:00+07:00`,
    ).toISOString()

    rescheduleTrip.mutate(
      { tripId: trip.id, departureTime: nextDepartureIso, reason: trimmedReason },
      {
        onSuccess: (updated) => {
          handleOpenChange(false)
          onRescheduled(updated)
        },
      },
    )
  }

  const errorMessage =
    clientError ?? (rescheduleTrip.error ? getErrorMessage(rescheduleTrip.error) : null)

  return (
    <Dialog open={trip !== null} onOpenChange={handleOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader className="space-y-2 text-left">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
              <Clock className="size-5" aria-hidden />
            </div>
            <div className="space-y-0.5">
              <DialogTitle className="text-base font-semibold">Đổi giờ khởi hành</DialogTitle>
              <DialogDescription className="text-xs">
                {trip
                  ? `${trip.tripCode} · ${trip.originStop.name} → ${trip.destinationStop.name}`
                  : null}
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        <form onSubmit={handleSubmit} noValidate className="space-y-4">
          {errorMessage && (
            <div
              role="alert"
              className="flex items-start gap-2 rounded-xl border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive"
            >
              <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
              <span>{errorMessage}</span>
            </div>
          )}

          <div className="space-y-1.5">
            <Label htmlFor="reschedule-departure-time">Giờ khởi hành mới *</Label>
            <Input
              id="reschedule-departure-time"
              type="time"
              min={allowedWindow?.from}
              max={allowedWindow?.to}
              value={effectiveClock}
              onChange={(event) => {
                setDepartureClock(event.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={rescheduleTrip.isPending}
              required
            />
            {allowedWindow && (
              <p className="text-xs text-muted-foreground">
                Khung giờ hợp lệ: {allowedWindow.from} – {allowedWindow.to}
              </p>
            )}
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="reschedule-reason">Lý do đổi giờ *</Label>
            <Input
              id="reschedule-reason"
              placeholder="VD: Điều chỉnh theo lịch xe tăng cường"
              value={reason}
              maxLength={250}
              onChange={(event) => {
                setReason(event.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={rescheduleTrip.isPending}
              required
            />
          </div>

          <DialogFooter className="gap-2 sm:gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={rescheduleTrip.isPending}
            >
              Hủy bỏ
            </Button>
            <Button type="submit" disabled={rescheduleTrip.isPending}>
              {rescheduleTrip.isPending ? 'Đang lưu...' : 'Xác nhận đổi giờ'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
