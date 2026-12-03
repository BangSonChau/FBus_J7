import { useMemo, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { AlertCircle } from 'lucide-react'
import { useVehicles } from '@/features/vehicles/hooks/useVehicles'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/components/ui/card'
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
import { cn } from '@/shared/lib/utils'
import { useCreateTrip } from '../hooks/useCreateTrip'
import { useUpdateDraftTrip } from '../hooks/useDraftTripActions'
import {
  DIRECTION_LABELS,
  SLOT_OPTIONS,
  formatTimeVN,
  getDepartureWindow,
  getTomorrowDateInput,
  type CreateTripInput,
  type StopItem,
  type TripDirection,
  type TripSummary,
} from '../types'

interface OpenTripFormProps {
  stops: StopItem[]
  stopsLoading: boolean
  onDateSync?: (serviceDate: string) => void
  /** Tạo mới: gọi sau khi "Lưu nháp" hoặc "Công bố ngay" thành công. */
  onCreated?: (trip: TripSummary) => void
  /** Sửa bản nháp: form khởi tạo từ chuyến này, lưu bằng PUT, không có nút công bố. */
  editingTrip?: TripSummary
  onSaved?: (trip: TripSummary) => void
}

interface VehicleOption {
  id: string
  name: string
  licensePlate: string
  color: string
  capacity: number
}

function formatVehicleOption(vehicle: VehicleOption): string {
  return `${vehicle.name} · ${vehicle.licensePlate} · ${vehicle.color} · ${vehicle.capacity} ghế`
}

export function OpenTripForm({
  stops,
  stopsLoading,
  onDateSync,
  onCreated,
  editingTrip,
  onSaved,
}: OpenTripFormProps) {
  const [serviceDate, setServiceDate] = useState(editingTrip?.serviceDate ?? getTomorrowDateInput())
  const [slotKey, setSlotKey] = useState<string>(editingTrip?.slotKey ?? SLOT_OPTIONS[0].value)
  const [direction, setDirection] = useState<TripDirection>(editingTrip?.direction ?? 'TO_CAMPUS')
  const [selectedOriginId, setSelectedOriginId] = useState(editingTrip?.originStop.id ?? '')
  const [selectedDestinationId, setSelectedDestinationId] = useState(
    editingTrip?.destinationStop.id ?? '',
  )
  // null = Admin chưa tự nhập ⇒ dùng đầu khung giờ cho phép của slot + chiều hiện tại (không ghi đè giờ đã nhập)
  const [clockInput, setClockInput] = useState<string | null>(
    editingTrip ? formatTimeVN(editingTrip.departureTime) : null,
  )
  const [capacityInput, setCapacityInput] = useState(String(editingTrip?.capacity ?? 45))
  const [selectedVehicleId, setSelectedVehicleId] = useState(editingTrip?.vehicle?.id ?? '')
  const [includeBackup, setIncludeBackup] = useState(false)
  const [clientError, setClientError] = useState<string | null>(null)

  // Form sửa nằm trong dialog cùng trang với form tạo ⇒ tiền tố id để không trùng id/label.
  const fid = (name: string) => `${editingTrip ? 'edit-' : ''}trip-${name}`

  const createTrip = useCreateTrip()
  const updateDraft = useUpdateDraftTrip()
  const isPending = createTrip.isPending || updateDraft.isPending

  const campusStops = useMemo(() => stops.filter((s) => s.isCampus), [stops])
  const pickupStops = useMemo(() => stops.filter((s) => !s.isCampus), [stops])

  const slot = SLOT_OPTIONS.find((item) => item.value === slotKey) ?? SLOT_OPTIONS[0]
  const departureWindow = getDepartureWindow(slot, direction)
  const departureClock = clockInput ?? departureWindow.from

  const originOptions = direction === 'TO_CAMPUS' ? pickupStops : campusStops
  const destinationOptions = direction === 'TO_CAMPUS' ? campusStops : pickupStops

  // Suy diễn giá trị hợp lệ theo chiều di chuyển mà không cần useEffect
  const originStopId = originOptions.some((s) => s.id === selectedOriginId)
    ? selectedOriginId
    : (originOptions[0]?.id ?? '')
  const destinationStopId = destinationOptions.some((s) => s.id === selectedDestinationId)
    ? selectedDestinationId
    : (destinationOptions[0]?.id ?? '')

  // Xe của trạm ngoài trường trên tuyến (BR-04); xe dự phòng chỉ hiện khi bật tùy chọn.
  const pickupStopId = direction === 'TO_CAMPUS' ? originStopId : destinationStopId
  const vehiclesQuery = useVehicles(
    {
      stopId: pickupStopId,
      includeBackup,
      onlyActive: true,
      serviceDate,
      slotKey,
      direction,
    },
    Boolean(pickupStopId && serviceDate),
  )

  const vehicleOptions = useMemo<VehicleOption[]>(() => {
    const options: VehicleOption[] = (vehiclesQuery.data ?? []).map((v) => ({
      id: v.id,
      name: v.name,
      licensePlate: v.licensePlate,
      color: v.color,
      capacity: Number(v.capacity),
    }))
    // Khi sửa nháp, xe đang gắn bị loại khỏi danh sách "xe rảnh" vì chính bản nháp này giữ chỗ.
    const own = editingTrip?.vehicle
    if (own && !options.some((v) => v.id === own.id)) {
      options.unshift({
        id: own.id,
        name: own.name,
        licensePlate: own.licensePlate,
        color: own.color,
        capacity: Number(own.capacity),
      })
    }
    return options
  }, [vehiclesQuery.data, editingTrip])

  const vehicleId = vehicleOptions.some((v) => v.id === selectedVehicleId) ? selectedVehicleId : ''
  const selectedVehicle = vehicleOptions.find((v) => v.id === vehicleId)
  const noVehicleAvailable = !vehiclesQuery.isLoading && vehicleOptions.length === 0

  // Đổi bất kỳ bộ lọc nào quyết định danh sách xe ⇒ bỏ chọn xe cũ.
  function resetVehicle() {
    setSelectedVehicleId('')
    setClientError(null)
  }

  function handleDirectionChange(nextDirection: TripDirection) {
    setDirection(nextDirection)
    setSelectedOriginId('')
    setSelectedDestinationId('')
    resetVehicle()
  }

  function handleVehicleChange(nextVehicleId: string) {
    setSelectedVehicleId(nextVehicleId)
    const picked = vehicleOptions.find((v) => v.id === nextVehicleId)
    if (picked) setCapacityInput(String(picked.capacity))
    setClientError(null)
  }

  function submit(publishNow: boolean) {
    if (!serviceDate) {
      setClientError('Vui lòng chọn ngày chạy.')
      return
    }

    if (!originStopId || !destinationStopId) {
      setClientError('Vui lòng chọn đầy đủ điểm xuất phát và điểm kết thúc.')
      return
    }

    if (originStopId === destinationStopId) {
      setClientError('Điểm xuất phát và điểm kết thúc không được trùng nhau.')
      return
    }

    if (!departureClock) {
      setClientError('Vui lòng chọn giờ khởi hành.')
      return
    }

    // Giờ chạy là giờ Việt Nam (BR-03), không phụ thuộc múi giờ trình duyệt
    const departureDate = new Date(`${serviceDate}T${departureClock}:00+07:00`)
    if (Number.isNaN(departureDate.getTime()) || departureDate.getTime() <= Date.now()) {
      setClientError('Giờ khởi hành phải nằm ở tương lai.')
      return
    }

    if (departureClock < departureWindow.from || departureClock > departureWindow.to) {
      setClientError(
        `Giờ khởi hành ${DIRECTION_LABELS[direction]} của ${slot.label.split(' · ')[0]} phải trong khoảng ${departureWindow.from}–${departureWindow.to}.`,
      )
      return
    }

    const parsedCapacity = Number(capacityInput)
    if (!Number.isInteger(parsedCapacity) || parsedCapacity < 1) {
      setClientError('Sức chứa phải là số nguyên lớn hơn hoặc bằng 1.')
      return
    }

    if (!selectedVehicle) {
      setClientError('Vui lòng chọn xe cho chuyến.')
      return
    }

    if (parsedCapacity > selectedVehicle.capacity) {
      setClientError(`Sức chứa tối đa ${selectedVehicle.capacity} ghế theo xe đã chọn.`)
      return
    }

    setClientError(null)
    const input: CreateTripInput = {
      serviceDate,
      slotKey,
      direction,
      originStopId,
      destinationStopId,
      departureTime: departureDate.toISOString(),
      capacity: parsedCapacity,
      vehicleId: selectedVehicle.id,
      publishNow,
    }

    if (editingTrip) {
      updateDraft.mutate(
        { tripId: editingTrip.id, input: { ...input, publishNow: false } },
        { onSuccess: (saved) => onSaved?.(saved) },
      )
      return
    }

    createTrip.mutate(input, {
      onSuccess: (created) => {
        setSelectedVehicleId('')
        onCreated?.(created)
      },
    })
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    submit(false) // Enter trong form = Lưu nháp (an toàn, chưa công bố cho sinh viên)
  }

  const mutationError = createTrip.error ?? updateDraft.error
  const errorMessage = clientError ?? (mutationError ? getErrorMessage(mutationError) : null)

  const form = (
    <form onSubmit={handleSubmit} noValidate className="space-y-4">
      {errorMessage && (
        <div
          role="alert"
          className="flex items-start gap-2 rounded-lg border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{errorMessage}</span>
        </div>
      )}

      <div className="space-y-1.5">
        <Label>Chiều di chuyển *</Label>
        <div className="grid grid-cols-2 gap-1 rounded-xl bg-muted p-1">
          {(['TO_CAMPUS', 'FROM_CAMPUS'] as const).map((item) => (
            <button
              key={item}
              type="button"
              disabled={isPending}
              onClick={() => handleDirectionChange(item)}
              className={cn(
                'rounded-lg px-3 py-2 text-xs font-medium transition-all',
                direction === item
                  ? 'bg-background text-foreground shadow-xs'
                  : 'text-muted-foreground hover:text-foreground',
              )}
            >
              {DIRECTION_LABELS[item]}
            </button>
          ))}
        </div>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <div className="space-y-1.5">
          <Label htmlFor={fid('service-date')}>Ngày chạy *</Label>
          <Input
            id={fid('service-date')}
            type="date"
            value={serviceDate}
            onChange={(event) => {
              const nextDate = event.target.value
              setServiceDate(nextDate)
              onDateSync?.(nextDate)
              resetVehicle()
            }}
            disabled={isPending}
            required
          />
        </div>

        <div className="space-y-1.5">
          <Label htmlFor={fid('departure-time')}>Giờ khởi hành *</Label>
          <Input
            id={fid('departure-time')}
            type="time"
            value={departureClock}
            min={departureWindow.from}
            max={departureWindow.to}
            onChange={(event) => {
              setClockInput(event.target.value)
              if (clientError) setClientError(null)
            }}
            aria-describedby={fid('departure-hint')}
            disabled={isPending}
            required
          />
          <p id={fid('departure-hint')} className="text-xs text-muted-foreground">
            Giờ cho phép: {departureWindow.from}–{departureWindow.to}
          </p>
        </div>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor={fid('slot')}>Khung giờ / slot *</Label>
        <Select
          value={slotKey}
          onValueChange={(value) => {
            setSlotKey(value)
            resetVehicle()
          }}
          disabled={isPending}
        >
          <SelectTrigger id={fid('slot')} className="w-full">
            <SelectValue placeholder="Chọn khung giờ" />
          </SelectTrigger>
          <SelectContent>
            {SLOT_OPTIONS.map((slot) => (
              <SelectItem key={slot.value} value={slot.value}>
                {slot.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      <div className="space-y-3">
        <div className="min-w-0 space-y-1.5">
          <Label htmlFor={fid('origin-stop')}>Điểm xuất phát *</Label>
          <Select
            value={originStopId}
            onValueChange={(value) => {
              setSelectedOriginId(value)
              resetVehicle()
            }}
            disabled={stopsLoading || isPending || originOptions.length === 0}
          >
            <SelectTrigger id={fid('origin-stop')} className="w-full min-w-0">
              <SelectValue placeholder={stopsLoading ? 'Đang tải...' : 'Chọn điểm đi'} />
            </SelectTrigger>
            <SelectContent>
              {originOptions.map((stop) => (
                <SelectItem key={stop.id} value={stop.id}>
                  {stop.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="min-w-0 space-y-1.5">
          <Label htmlFor={fid('destination-stop')}>Điểm kết thúc *</Label>
          <Select
            value={destinationStopId}
            onValueChange={(value) => {
              setSelectedDestinationId(value)
              resetVehicle()
            }}
            disabled={stopsLoading || isPending || destinationOptions.length === 0}
          >
            <SelectTrigger id={fid('destination-stop')} className="w-full min-w-0">
              <SelectValue placeholder={stopsLoading ? 'Đang tải...' : 'Chọn điểm đến'} />
            </SelectTrigger>
            <SelectContent>
              {destinationOptions.map((stop) => (
                <SelectItem key={stop.id} value={stop.id}>
                  {stop.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
      </div>

      <div className="space-y-1.5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <Label htmlFor={fid('vehicle')}>Xe chạy chuyến *</Label>
          <label
            htmlFor={fid('include-backup')}
            className="flex cursor-pointer items-center gap-1.5 text-xs text-muted-foreground"
          >
            <input
              id={fid('include-backup')}
              type="checkbox"
              checked={includeBackup}
              onChange={(event) => {
                setIncludeBackup(event.target.checked)
                resetVehicle()
              }}
              disabled={isPending}
              className="size-3.5 accent-primary"
            />
            Gồm xe dự phòng
          </label>
        </div>
        <Select
          value={vehicleId}
          onValueChange={handleVehicleChange}
          disabled={isPending || vehiclesQuery.isLoading || vehicleOptions.length === 0}
        >
          <SelectTrigger id={fid('vehicle')} className="w-full min-w-0">
            <SelectValue
              placeholder={vehiclesQuery.isLoading ? 'Đang tải xe...' : 'Chọn xe còn rảnh'}
            />
          </SelectTrigger>
          <SelectContent>
            {vehicleOptions.map((vehicle) => (
              <SelectItem key={vehicle.id} value={vehicle.id}>
                {formatVehicleOption(vehicle)}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {noVehicleAvailable && (
          <p role="note" className="text-xs text-muted-foreground">
            Không còn xe khả dụng cho trạm, ngày và ca này.{' '}
            <Link to="/admin/vehicles" className="font-medium text-primary underline">
              Thêm hoặc bật xe tại Quản lý xe
            </Link>
            {includeBackup ? '.' : ' hoặc bật "Gồm xe dự phòng".'}
          </p>
        )}
        {vehiclesQuery.error && (
          <p role="alert" className="text-xs text-destructive">
            {getErrorMessage(vehiclesQuery.error)}
          </p>
        )}
      </div>

      <div className="space-y-1.5">
        <Label htmlFor={fid('capacity')}>Sức chứa (ghế) *</Label>
        <Input
          id={fid('capacity')}
          type="number"
          min={1}
          max={selectedVehicle?.capacity}
          step={1}
          value={capacityInput}
          onChange={(event) => {
            setCapacityInput(event.target.value)
            if (clientError) setClientError(null)
          }}
          disabled={isPending}
          required
        />
        {selectedVehicle && (
          <p className="text-xs text-muted-foreground">
            Tối đa {selectedVehicle.capacity} ghế theo xe đã chọn.
          </p>
        )}
      </div>

      {editingTrip ? (
        <Button type="submit" size="lg" className="w-full" disabled={isPending}>
          {updateDraft.isPending ? 'Đang lưu...' : 'Lưu thay đổi'}
        </Button>
      ) : (
        <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
          <Button type="submit" size="lg" variant="outline" disabled={isPending}>
            {createTrip.isPending && !createTrip.variables?.publishNow ? 'Đang lưu...' : 'Lưu nháp'}
          </Button>
          <Button type="button" size="lg" disabled={isPending} onClick={() => submit(true)}>
            {createTrip.isPending && createTrip.variables?.publishNow
              ? 'Đang công bố...'
              : 'Công bố ngay'}
          </Button>
        </div>
      )}
    </form>
  )

  if (editingTrip) return form

  return (
    <Card className="rounded-2xl border-border/80 shadow-xs">
      <CardHeader>
        <CardTitle>Tạo chuyến xe mới</CardTitle>
      </CardHeader>
      <CardContent>{form}</CardContent>
    </Card>
  )
}
