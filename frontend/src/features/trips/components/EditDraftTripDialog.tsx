import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/shared/components/ui/dialog'
import type { StopItem, TripSummary } from '../types'
import { OpenTripForm } from './OpenTripForm'

interface EditDraftTripDialogProps {
  trip: TripSummary | null
  stops: StopItem[]
  stopsLoading: boolean
  onOpenChange: (open: boolean) => void
  onSaved: (trip: TripSummary) => void
}

/** Sửa mọi trường của bản nháp (PUT); form được dựng lại theo `key` mỗi lần mở một chuyến khác. */
export function EditDraftTripDialog({
  trip,
  stops,
  stopsLoading,
  onOpenChange,
  onSaved,
}: EditDraftTripDialogProps) {
  return (
    <Dialog open={trip !== null} onOpenChange={onOpenChange}>
      <DialogContent className="max-h-[90vh] overflow-y-auto rounded-2xl sm:max-w-lg">
        <DialogHeader className="space-y-1 text-left">
          <DialogTitle className="text-base font-semibold">Sửa bản nháp</DialogTitle>
          <DialogDescription className="text-xs">
            {trip ? `${trip.tripCode} · chưa công bố, sinh viên chưa thấy chuyến này.` : null}
          </DialogDescription>
        </DialogHeader>
        {trip && (
          <OpenTripForm
            key={trip.id}
            stops={stops}
            stopsLoading={stopsLoading}
            editingTrip={trip}
            onSaved={(saved) => {
              onOpenChange(false)
              onSaved(saved)
            }}
          />
        )}
      </DialogContent>
    </Dialog>
  )
}
