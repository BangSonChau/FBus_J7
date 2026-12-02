import { useState, type FormEvent } from 'react'
import { AlertCircle, AlertTriangle, Info } from 'lucide-react'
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
import { useCancelTrip } from '../hooks/useCancelTrip'
import { formatTimeVN, type TripSummary } from '../types'

interface CancelTripDialogProps {
  trip: TripSummary | null
  onOpenChange: (open: boolean) => void
  onCancelled: (trip: TripSummary) => void
}

export function CancelTripDialog({ trip, onOpenChange, onCancelled }: CancelTripDialogProps) {
  const [reason, setReason] = useState('')
  const [clientError, setClientError] = useState<string | null>(null)
  const cancelTrip = useCancelTrip()

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      setReason('')
      setClientError(null)
      cancelTrip.reset()
    }
    onOpenChange(nextOpen)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!trip) return

    const trimmedReason = reason.trim()
    if (!trimmedReason) {
      setClientError('Vui lòng nhập lý do hủy chuyến.')
      return
    }

    setClientError(null)
    cancelTrip.mutate(
      { tripId: trip.id, reason: trimmedReason },
      {
        onSuccess: (cancelled) => {
          handleOpenChange(false)
          onCancelled(cancelled)
        },
      },
    )
  }

  const errorMessage = clientError ?? (cancelTrip.error ? getErrorMessage(cancelTrip.error) : null)

  return (
    <Dialog open={trip !== null} onOpenChange={handleOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader className="space-y-2 text-left">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
              <AlertTriangle className="size-5" aria-hidden />
            </div>
            <div className="space-y-0.5">
              <DialogTitle className="text-base font-semibold">Xác nhận hủy chuyến</DialogTitle>
              <DialogDescription className="text-xs">
                {trip
                  ? `${trip.tripCode} · ${trip.originStop.name} → ${trip.destinationStop.name} (${formatTimeVN(trip.departureTime)})`
                  : null}
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        <form onSubmit={handleSubmit} noValidate className="space-y-4">
          <div className="flex items-start gap-2.5 rounded-xl border border-amber-200/80 bg-amber-50/70 px-3 py-2.5 text-xs leading-relaxed text-amber-900">
            <Info className="mt-0.5 size-4 shrink-0 text-amber-600" aria-hidden />
            <span>Toàn bộ vé sẽ bị hủy và sinh viên sẽ được thông báo ngay sau khi xác nhận.</span>
          </div>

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
            <Label htmlFor="cancel-trip-reason">Lý do hủy chuyến *</Label>
            <Input
              id="cancel-trip-reason"
              placeholder="VD: Xe bảo trì đột xuất"
              value={reason}
              maxLength={250}
              onChange={(event) => {
                setReason(event.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={cancelTrip.isPending}
              required
            />
          </div>

          <DialogFooter className="gap-2 sm:gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={cancelTrip.isPending}
            >
              Giữ lại chuyến
            </Button>
            <Button type="submit" variant="destructive" disabled={cancelTrip.isPending}>
              {cancelTrip.isPending ? 'Đang hủy...' : 'Xác nhận hủy chuyến'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
