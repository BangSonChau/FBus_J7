import { useState, type FormEvent } from 'react'
import { AlertCircle, AlertTriangle, Clock } from 'lucide-react'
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

const TWELVE_HOURS_MS = 12 * 60 * 60 * 1000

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
  const [capacityInput, setCapacityInput] = useState('')
  const [reason, setReason] = useState('')
  const [clientError, setClientError] = useState<string | null>(null)
  const rescheduleTrip = useRescheduleTrip()

  const isLocked = trip?.status === 'LOCKED'
  const slotOption = trip ? SLOT_OPTIONS.find((item) => item.value === trip.slotKey) : undefined
  const allowedWindow = trip && slotOption ? getDepartureWindow(slotOption, trip.direction) : null

  const currentClock = trip ? formatTimeVN(trip.departureTime) : ''
  const effectiveClock = departureClock || currentClock
  const effectiveCapacity = capacityInput || (trip ? String(trip.capacity) : '')

  const bookedSeats = trip ? Math.max(0, trip.capacity - trip.availableSeats) : 0
  const maxVehicleCapacity = trip?.vehicle ? Number(trip.vehicle.capacity) : null

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      setDepartureClock('')
      setCapacityInput('')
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

    const nextDepartureDate = new Date(`${trip.serviceDate}T${effectiveClock}:00+07:00`)
    const currentDepartureDate = new Date(trip.departureTime)
    const timeChanged = effectiveClock !== currentClock

    if (isLocked) {
      if (
        !timeChanged ||
        Number.isNaN(nextDepartureDate.getTime()) ||
        nextDepartureDate.getTime() <= currentDepartureDate.getTime()
      ) {
        setClientError('Chuyến đã khóa danh sách — chỉ được dời giờ khởi hành trễ hơn hiện tại.')
        return
      }
    } else if (timeChanged) {
      if (nextDepartureDate.getTime() - Date.now() <= TWELVE_HOURS_MS) {
        setClientError(
          'Giờ khởi hành mới phải cách hiện tại ít nhất 12 giờ (trước mốc chốt danh sách).',
        )
        return
      }
    }

    let nextCapacity: number | undefined
    const parsedCapacity = Number(effectiveCapacity)
    const capacityChanged = !isLocked && parsedCapacity !== trip.capacity

    if (!isLocked) {
      if (!Number.isInteger(parsedCapacity) || parsedCapacity < 1) {
        setClientError('Sức chứa phải là số nguyên lớn hơn hoặc bằng 1.')
        return
      }
      if (parsedCapacity < bookedSeats) {
        setClientError(`Sức chứa không được nhỏ hơn số ghế đã đặt (${bookedSeats} ghế).`)
        return
      }
      if (maxVehicleCapacity !== null && parsedCapacity > maxVehicleCapacity) {
        setClientError(`Sức chứa không được vượt quá sức chứa của xe (${maxVehicleCapacity} ghế).`)
        return
      }
      if (capacityChanged) {
        nextCapacity = parsedCapacity
      }
    }

    if (!timeChanged && nextCapacity === undefined) {
      setClientError('Chưa có thay đổi nào để lưu.')
      return
    }

    const trimmedReason = reason.trim()
    if (timeChanged && !trimmedReason) {
      setClientError('Vui lòng nhập lý do đổi giờ.')
      return
    }

    setClientError(null)
    rescheduleTrip.mutate(
      {
        tripId: trip.id,
        departureTime: timeChanged ? nextDepartureDate.toISOString() : undefined,
        capacity: nextCapacity,
        reason: trimmedReason || undefined,
      },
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
              <DialogTitle className="text-base font-semibold">
                {isLocked ? 'Dời giờ khởi hành (Chuyến đã khóa)' : 'Đổi giờ & sửa ghế'}
              </DialogTitle>
              <DialogDescription className="text-xs">
                {trip
                  ? `${trip.tripCode} · ${trip.originStop.name} → ${trip.destinationStop.name}`
                  : null}
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        <form onSubmit={handleSubmit} noValidate className="space-y-4">
          {isLocked && (
            <div
              role="note"
              className="flex items-start gap-2 rounded-xl border border-amber-300 bg-amber-50 px-3 py-2.5 text-xs text-amber-900"
            >
              <AlertTriangle className="mt-0.5 size-4 shrink-0 text-amber-700" aria-hidden />
              <span>
                Lưu ý: <strong>danh sách đã chốt, sinh viên không hủy vé được</strong>. Bạn chỉ có
                thể dời giờ trễ hơn giờ hiện tại ({currentClock}) và không thể sửa sức chứa.
              </span>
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

          <div className="space-y-1.5">
            <Label htmlFor="reschedule-departure-time">Giờ khởi hành mới *</Label>
            <Input
              id="reschedule-departure-time"
              type="time"
              min={isLocked ? currentClock : allowedWindow?.from}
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
                {isLocked ? ` (phải sau ${currentClock})` : ''}
              </p>
            )}
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="reschedule-capacity">Sức chứa (ghế)</Label>
            <Input
              id="reschedule-capacity"
              type="number"
              min={Math.max(1, bookedSeats)}
              max={maxVehicleCapacity ?? undefined}
              value={effectiveCapacity}
              onChange={(event) => {
                setCapacityInput(event.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={isLocked || rescheduleTrip.isPending}
            />
            <p className="text-xs text-muted-foreground">
              {isLocked
                ? 'Không thể sửa sức chứa khi chuyến đã khóa danh sách.'
                : `Đã đặt ${bookedSeats} ghế${
                    maxVehicleCapacity !== null
                      ? ` · Tối đa theo xe: ${maxVehicleCapacity} ghế`
                      : ''
                  }.`}
            </p>
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="reschedule-reason">
              Lý do thay đổi {effectiveClock !== currentClock ? '*' : '(tùy chọn)'}
            </Label>
            <Input
              id="reschedule-reason"
              placeholder="VD: Điều chỉnh theo lịch xe tăng cường"
              value={reason}
              maxLength={500}
              onChange={(event) => {
                setReason(event.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={rescheduleTrip.isPending}
              required={effectiveClock !== currentClock}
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
              {rescheduleTrip.isPending ? 'Đang lưu...' : 'Lưu thay đổi'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

export const EditTripScheduleDialog = RescheduleTripDialog
