import { useState, type FormEvent } from 'react'
import { AlertCircle } from 'lucide-react'
import type { Stop } from '@/features/stops/services/stop.service'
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
import { useCreateVehicle, useUpdateVehicle } from '../hooks/useVehicles'
import type { Vehicle } from '../types'

const BACKUP_VALUE = '__BACKUP__'
const MAX_FUEL_CONSUMPTION = 100
const MAX_AVERAGE_SPEED = 150

/** Ô trống = chưa khai báo (null); ngược lại phải là số trong (0, max], nếu không trả NaN để báo lỗi. */
function parseOptionalNumber(input: string, max: number): number | null {
  const trimmed = input.trim()
  if (trimmed === '') return null
  const value = Number(trimmed)
  return Number.isFinite(value) && value > 0 && value <= max ? value : Number.NaN
}

const toInput = (value: number | string | null | undefined) =>
  value === null || value === undefined ? '' : String(value)

interface VehicleFormDialogProps {
  open: boolean
  vehicle: Vehicle | null
  stops: Stop[]
  onOpenChange: (open: boolean) => void
  onSaved: (message: string) => void
}

interface VehicleFormInnerProps {
  vehicle: Vehicle | null
  stops: Stop[]
  onClose: () => void
  onSaved: (message: string) => void
}

function VehicleFormInner({ vehicle, stops, onClose, onSaved }: VehicleFormInnerProps) {
  const isEditing = vehicle !== null
  const [name, setName] = useState(vehicle?.name ?? '')
  const [licensePlate, setLicensePlate] = useState(vehicle?.licensePlate ?? '')
  const [color, setColor] = useState(vehicle?.color ?? '')
  const [capacityInput, setCapacityInput] = useState(vehicle ? String(vehicle.capacity) : '45')
  const [assignedStopValue, setAssignedStopValue] = useState(
    vehicle ? (vehicle.assignedStop?.id ?? BACKUP_VALUE) : BACKUP_VALUE,
  )
  const [fuelInput, setFuelInput] = useState(toInput(vehicle?.fuelConsumptionLitersPer100Km))
  const [speedInput, setSpeedInput] = useState(toInput(vehicle?.averageSpeedKmh))
  const [clientError, setClientError] = useState<string | null>(null)

  const createVehicle = useCreateVehicle()
  const updateVehicle = useUpdateVehicle()

  const pickupStops = stops.filter((s) => !s.isCampus && s.isActive)
  const isPending = createVehicle.isPending || updateVehicle.isPending
  const mutationError = createVehicle.error ?? updateVehicle.error
  const errorMessage = clientError ?? (mutationError ? getErrorMessage(mutationError) : null)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const trimmedName = name.trim()
    const normalizedPlate = licensePlate.trim().toUpperCase()
    const trimmedColor = color.trim()
    const parsedCapacity = Number(capacityInput)

    if (!trimmedName || trimmedName.length > 50) {
      setClientError('Vui lòng nhập tên xe (1–50 ký tự).')
      return
    }
    if (!normalizedPlate || normalizedPlate.length > 20) {
      setClientError('Vui lòng nhập biển số xe (1–20 ký tự).')
      return
    }
    if (!trimmedColor || trimmedColor.length > 30) {
      setClientError('Vui lòng nhập màu xe (1–30 ký tự).')
      return
    }
    if (!Number.isInteger(parsedCapacity) || parsedCapacity < 1) {
      setClientError('Sức chứa phải là số nguyên lớn hơn hoặc bằng 1.')
      return
    }
    const fuelConsumptionLitersPer100Km = parseOptionalNumber(fuelInput, MAX_FUEL_CONSUMPTION)
    if (Number.isNaN(fuelConsumptionLitersPer100Km)) {
      setClientError(
        `Mức tiêu hao phải lớn hơn 0 và không vượt quá ${MAX_FUEL_CONSUMPTION} lít/100 km (hoặc để trống).`,
      )
      return
    }
    const averageSpeedKmh = parseOptionalNumber(speedInput, MAX_AVERAGE_SPEED)
    if (Number.isNaN(averageSpeedKmh)) {
      setClientError(
        `Vận tốc trung bình phải lớn hơn 0 và không vượt quá ${MAX_AVERAGE_SPEED} km/h (hoặc để trống).`,
      )
      return
    }

    const isBackup = assignedStopValue === BACKUP_VALUE
    const assignedStopId = isBackup ? null : assignedStopValue

    setClientError(null)
    if (isEditing) {
      updateVehicle.mutate(
        {
          vehicleId: vehicle.id,
          body: {
            name: trimmedName,
            licensePlate: normalizedPlate,
            color: trimmedColor,
            capacity: parsedCapacity,
            assignedStopId,
            isBackup,
            fuelConsumptionLitersPer100Km,
            averageSpeedKmh,
          },
        },
        {
          onSuccess: (updated) => {
            onClose()
            onSaved(`Đã cập nhật xe "${updated.name}" (${updated.licensePlate}).`)
          },
        },
      )
      return
    }

    createVehicle.mutate(
      {
        name: trimmedName,
        licensePlate: normalizedPlate,
        color: trimmedColor,
        capacity: parsedCapacity,
        assignedStopId,
        fuelConsumptionLitersPer100Km,
        averageSpeedKmh,
      },
      {
        onSuccess: (created) => {
          onClose()
          onSaved(`Đã thêm xe "${created.name}" (${created.licensePlate}).`)
        },
      },
    )
  }

  return (
    <form onSubmit={handleSubmit} noValidate className="space-y-4">
      {errorMessage && (
        <div
          role="alert"
          className="flex items-start gap-2 rounded-lg border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
          <span>{errorMessage}</span>
        </div>
      )}

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <div className="space-y-1.5">
          <Label htmlFor="vehicle-name">Tên xe *</Label>
          <Input
            id="vehicle-name"
            placeholder="VD: F-Bus 01"
            value={name}
            maxLength={50}
            onChange={(e) => {
              setName(e.target.value)
              if (clientError) setClientError(null)
            }}
            disabled={isPending}
            required
          />
        </div>

        <div className="space-y-1.5">
          <Label htmlFor="vehicle-plate">Biển số *</Label>
          <Input
            id="vehicle-plate"
            placeholder="VD: 51B-123.45"
            value={licensePlate}
            maxLength={20}
            className="font-mono uppercase"
            onChange={(e) => {
              setLicensePlate(e.target.value)
              if (clientError) setClientError(null)
            }}
            disabled={isPending}
            required
          />
        </div>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <div className="space-y-1.5">
          <Label htmlFor="vehicle-color">Màu xe *</Label>
          <Input
            id="vehicle-color"
            placeholder="VD: Cam trắng"
            value={color}
            maxLength={30}
            onChange={(e) => {
              setColor(e.target.value)
              if (clientError) setClientError(null)
            }}
            disabled={isPending}
            required
          />
        </div>

        <div className="space-y-1.5">
          <Label htmlFor="vehicle-capacity">Sức chứa (ghế) *</Label>
          <Input
            id="vehicle-capacity"
            type="number"
            min={1}
            value={capacityInput}
            onChange={(e) => {
              setCapacityInput(e.target.value)
              if (clientError) setClientError(null)
            }}
            disabled={isPending}
            required
          />
        </div>
      </div>

      <div className="space-y-1.5">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div className="space-y-1.5">
            <Label htmlFor="vehicle-fuel">Mức tiêu hao (lít/100 km)</Label>
            <Input
              id="vehicle-fuel"
              type="number"
              inputMode="decimal"
              min={0}
              step="any"
              placeholder="VD: 22.5"
              value={fuelInput}
              onChange={(e) => {
                setFuelInput(e.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={isPending}
            />
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="vehicle-speed">Vận tốc trung bình (km/h)</Label>
            <Input
              id="vehicle-speed"
              type="number"
              inputMode="decimal"
              min={0}
              step="any"
              placeholder="VD: 30"
              value={speedInput}
              onChange={(e) => {
                setSpeedInput(e.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={isPending}
            />
          </div>
        </div>
        <p className="text-xs text-muted-foreground">
          Để trống nếu chưa biết. Xe thiếu một trong hai thông số sẽ không tham gia gợi ý đổi xe.
        </p>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="vehicle-stop">Phân công trạm</Label>
        <Select value={assignedStopValue} onValueChange={setAssignedStopValue} disabled={isPending}>
          <SelectTrigger id="vehicle-stop" className="w-full">
            <SelectValue placeholder="Chọn trạm hoặc xe dự phòng" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={BACKUP_VALUE}>Dự phòng (dùng chung mọi trạm)</SelectItem>
            {pickupStops.map((stop) => (
              <SelectItem key={stop.id} value={stop.id}>
                {stop.name}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      <DialogFooter className="gap-2 sm:gap-2">
        <Button type="button" variant="outline" onClick={onClose} disabled={isPending}>
          Hủy bỏ
        </Button>
        <Button type="submit" disabled={isPending}>
          {isPending ? 'Đang lưu...' : isEditing ? 'Lưu thay đổi' : 'Thêm xe'}
        </Button>
      </DialogFooter>
    </form>
  )
}

export function VehicleFormDialog({
  open,
  vehicle,
  stops,
  onOpenChange,
  onSaved,
}: VehicleFormDialogProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{vehicle ? 'Cập nhật thông tin xe' : 'Thêm xe mới'}</DialogTitle>
          <DialogDescription>
            Khai báo xe tuyến cố định theo trạm ngoài trường hoặc xe dự phòng dùng chung.
          </DialogDescription>
        </DialogHeader>

        {open && (
          <VehicleFormInner
            key={vehicle?.id ?? 'new'}
            vehicle={vehicle}
            stops={stops}
            onClose={() => onOpenChange(false)}
            onSaved={onSaved}
          />
        )}
      </DialogContent>
    </Dialog>
  )
}
