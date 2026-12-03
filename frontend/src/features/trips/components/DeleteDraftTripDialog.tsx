import { AlertCircle, AlertTriangle } from 'lucide-react'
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
import { useDeleteDraftTrip } from '../hooks/useDraftTripActions'
import { formatTimeVN, type TripSummary } from '../types'

interface DeleteDraftTripDialogProps {
  trip: TripSummary | null
  onOpenChange: (open: boolean) => void
  onDeleted: (trip: TripSummary) => void
}

export function DeleteDraftTripDialog({
  trip,
  onOpenChange,
  onDeleted,
}: DeleteDraftTripDialogProps) {
  const deleteDraft = useDeleteDraftTrip()

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) deleteDraft.reset()
    onOpenChange(nextOpen)
  }

  function handleConfirm() {
    if (!trip) return
    deleteDraft.mutate(trip.id, {
      onSuccess: () => {
        handleOpenChange(false)
        onDeleted(trip)
      },
    })
  }

  return (
    <Dialog open={trip !== null} onOpenChange={handleOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader className="space-y-2 text-left">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
              <AlertTriangle className="size-5" aria-hidden />
            </div>
            <div className="space-y-0.5">
              <DialogTitle className="text-base font-semibold">Xóa bản nháp</DialogTitle>
              <DialogDescription className="text-xs">
                {trip
                  ? `${trip.tripCode} · ${trip.originStop.name} → ${trip.destinationStop.name} (${formatTimeVN(trip.departureTime)})`
                  : null}
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        <p className="text-sm text-muted-foreground">
          Bản nháp sẽ bị xóa hẳn và xe được giải phóng ngay. Chưa có sinh viên nào đặt vé trên
          chuyến này.
        </p>

        {deleteDraft.error && (
          <div
            role="alert"
            className="flex items-start gap-2 rounded-xl border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
            <span>{getErrorMessage(deleteDraft.error)}</span>
          </div>
        )}

        <DialogFooter className="gap-2 sm:gap-2">
          <Button
            type="button"
            variant="outline"
            onClick={() => handleOpenChange(false)}
            disabled={deleteDraft.isPending}
          >
            Giữ lại
          </Button>
          <Button
            type="button"
            variant="destructive"
            onClick={handleConfirm}
            disabled={deleteDraft.isPending}
          >
            {deleteDraft.isPending ? 'Đang xóa...' : 'Xóa bản nháp'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
