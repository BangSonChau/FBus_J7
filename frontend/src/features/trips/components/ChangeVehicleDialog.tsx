import { useState, type FormEvent } from 'react'
import { AlertCircle, AlertTriangle, Bus, Plus } from 'lucide-react'
import type { Stop } from '@/features/stops/services/stop.service'
import { VehicleFormDialog } from '@/features/vehicles/components/VehicleFormDialog'
import { useVehicles } from '@/features/vehicles/hooks/useVehicles'
import { VehicleBadge } from '@/shared/components/VehicleBadge'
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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/shared/components/ui/select'
import { getErrorMessage } from '@/shared/errorMessages'
import { useChangeTripVehicle } from '../hooks/useChangeTripVehicle'
import type { TripSummary } from '../types'

interface ChangeVehicleDialogProps {
  trip: TripSummary | null
  stops: Stop[]
  onOpenChange: (open: boolean) => void
  onChanged: (trip: TripSummary) => void
}

export function ChangeVehicleDialog({
  trip,
  stops,
  onOpenChange,
  onChanged,
}: ChangeVehicleDialogProps) {
  const [selectedVehicleId, setSelectedVehicleId] = useState('')
  const [reason, setReason] = useState('')
  const [clientError, setClientError] = useState<string | null>(null)
  const [quickAddOpen, setQuickAddOpen] = useState(false)
  const changeVehicle = useChangeTripVehicle()

  const nonCampusStopId = trip
    ? trip.direction === 'TO_CAMPUS'
      ? trip.originStop.id
      : trip.destinationStop.id
    : undefined

  const { data: rawVehicles = [], isLoading: vehiclesLoading } = useVehicles(
    trip && nonCampusStopId
      ? {
          stopId: nonCampusStopId,
          includeBackup: true,
          onlyActive: true,
          serviceDate: trip.serviceDate,
          slotKey: trip.slotKey,
          direction: trip.direction,
        }
      : {},
    trip !== null && Boolean(nonCampusStopId),
  )

  const selectableVehicles = rawVehicles.filter((v) => v.id !== trip?.vehicle?.id)
  const selectedVehicle = selectableVehicles.find((v) => v.id === selectedVehicleId) ?? null
  const bookedSeats = trip ? Math.max(0, trip.capacity - trip.availableSeats) : 0

  const showLargerCapacityWarning = Boolean(
    trip &&
    selectedVehicle &&
    (trip.status === 'LOCKED' || trip.status === 'BOARDING') &&
    Number(selectedVehicle.capacity) > trip.capacity,
  )

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      setSelectedVehicleId('')
      setReason('')
      setClientError(null)
      setQuickAddOpen(false)
      changeVehicle.reset()
    }
    onOpenChange(nextOpen)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!trip) return

    if (!selectedVehicleId) {
      setClientError('Vui lòng chọn xe thay thế.')
      return
    }

    if (selectedVehicle && Number(selectedVehicle.capacity) < bookedSeats) {
      setClientError(
        `Xe mới (${selectedVehicle.capacity} ghế) nhỏ hơn số ghế đã đặt (${bookedSeats} ghế).`,
      )
      return
    }

    const trimmedReason = reason.trim()
    if (!trimmedReason) {
      setClientError('Vui lòng nhập lý do đổi xe.')
      return
    }

    setClientError(null)
    changeVehicle.mutate(
      { tripId: trip.id, vehicleId: selectedVehicleId, reason: trimmedReason },
      {
        onSuccess: (updated) => {
          handleOpenChange(false)
          onChanged(updated)
        },
      },
    )
  }

  const errorMessage =
    clientError ?? (changeVehicle.error ? getErrorMessage(changeVehicle.error) : null)

  return (
    <>
      <Dialog open={trip !== null} onOpenChange={handleOpenChange}>
        <DialogContent className="rounded-2xl sm:max-w-md">
          <DialogHeader className="space-y-2 text-left">
            <div className="flex items-center gap-3">
              <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
                <Bus className="size-5" aria-hidden />
              </div>
              <div className="space-y-0.5">
                <DialogTitle className="text-base font-semibold">Đổi xe cho chuyến</DialogTitle>
                <DialogDescription className="text-xs">
                  {trip
                    ? `${trip.tripCode} · ${trip.originStop.name} → ${trip.destinationStop.name}`
                    : null}
                </DialogDescription>
              </div>
            </div>
          </DialogHeader>

          <form onSubmit={handleSubmit} noValidate className="space-y-4">
            {trip?.vehicle && (
              <div className="rounded-xl border border-border/80 bg-muted/40 px-3 py-2 text-xs">
                <p className="mb-1 text-muted-foreground">Xe hiện tại:</p>
                <VehicleBadge vehicle={trip.vehicle} />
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

            {showLargerCapacityWarning && selectedVehicle && (
              <div
                role="note"
                className="flex items-start gap-2 rounded-xl border border-amber-300 bg-amber-50 px-3 py-2.5 text-xs text-amber-900"
              >
                <AlertTriangle className="mt-0.5 size-4 shrink-0 text-amber-700" aria-hidden />
                <span>
                  Chuyến đã chốt danh sách/đang đón khách: đổi sang xe{' '}
                  <strong>{selectedVehicle.capacity} ghế</strong> sẽ{' '}
                  <strong>không mở thêm chỗ đặt</strong> cho sinh viên.
                </span>
              </div>
            )}

            <div className="space-y-1.5">
              <div className="flex items-center justify-between gap-2">
                <Label htmlFor="change-vehicle-select">Xe thay thế *</Label>
                <Button
                  type="button"
                  variant="ghost"
                  size="sm"
                  className="h-auto px-2 py-0.5 text-xs text-primary"
                  onClick={() => setQuickAddOpen(true)}
                  disabled={changeVehicle.isPending}
                >
                  <Plus className="mr-1 size-3.5" aria-hidden />
                  Thêm nhanh xe mới
                </Button>
              </div>

              <Select
                value={selectedVehicleId}
                onValueChange={(val) => {
                  setSelectedVehicleId(val)
                  if (clientError) setClientError(null)
                }}
                disabled={changeVehicle.isPending || vehiclesLoading}
              >
                <SelectTrigger id="change-vehicle-select">
                  <SelectValue
                    placeholder={
                      vehiclesLoading ? 'Đang tải xe còn rảnh...' : 'Chọn xe còn rảnh hoặc dự phòng'
                    }
                  />
                </SelectTrigger>
                <SelectContent>
                  {selectableVehicles.length === 0 ? (
                    <div className="px-3 py-2 text-xs text-muted-foreground">
                      Không có xe khả dụng cho khung giờ này.
                    </div>
                  ) : (
                    selectableVehicles.map((v) => (
                      <SelectItem key={v.id} value={v.id}>
                        {v.licensePlate} · {v.name} ({v.capacity} ghế
                        {v.assignedStop ? ` · ${v.assignedStop.name}` : ' · Xe dự phòng'})
                      </SelectItem>
                    ))
                  )}
                </SelectContent>
              </Select>
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="change-vehicle-reason">Lý do đổi xe *</Label>
              <Input
                id="change-vehicle-reason"
                placeholder="VD: Xe cũ bảo trì đột xuất, đổi sang xe dự phòng"
                value={reason}
                maxLength={500}
                onChange={(event) => {
                  setReason(event.target.value)
                  if (clientError) setClientError(null)
                }}
                disabled={changeVehicle.isPending}
                required
              />
            </div>

            <DialogFooter className="gap-2 sm:gap-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => handleOpenChange(false)}
                disabled={changeVehicle.isPending}
              >
                Hủy bỏ
              </Button>
              <Button type="submit" disabled={changeVehicle.isPending}>
                {changeVehicle.isPending ? 'Đang lưu...' : 'Xác nhận đổi xe'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      <VehicleFormDialog
        open={quickAddOpen}
        vehicle={null}
        stops={stops}
        onOpenChange={setQuickAddOpen}
        onSaved={() => {
          setQuickAddOpen(false)
        }}
      />
    </>
  )
}
