import { useMemo, useState, type FormEvent } from 'react'
import { AlertCircle } from 'lucide-react'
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
import {
  DIRECTION_LABELS,
  SLOT_OPTIONS,
  getDepartureWindow,
  getTomorrowDateInput,
  type StopItem,
  type TripDirection,
  type TripSummary,
} from '../types'

interface OpenTripFormProps {
  stops: StopItem[]
  stopsLoading: boolean
  onDateSync?: (serviceDate: string) => void
  onCreated: (trip: TripSummary) => void
}

export function OpenTripForm({ stops, stopsLoading, onDateSync, onCreated }: OpenTripFormProps) {
  const [serviceDate, setServiceDate] = useState(getTomorrowDateInput)
  const [slotKey, setSlotKey] = useState<string>(SLOT_OPTIONS[0].value)
  const [direction, setDirection] = useState<TripDirection>('TO_CAMPUS')
  const [selectedOriginId, setSelectedOriginId] = useState('')
  const [selectedDestinationId, setSelectedDestinationId] = useState('')
  // null = Admin chưa tự nhập ⇒ dùng đầu khung giờ cho phép của slot + chiều hiện tại (không ghi đè giờ đã nhập)
  const [clockInput, setClockInput] = useState<string | null>(null)
  const [capacityInput, setCapacityInput] = useState('45')
  const [vehicleLabel, setVehicleLabel] = useState('')
  const [clientError, setClientError] = useState<string | null>(null)

  const createTrip = useCreateTrip()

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

  function handleDirectionChange(nextDirection: TripDirection) {
    setDirection(nextDirection)
    setSelectedOriginId('')
    setSelectedDestinationId('')
    setClientError(null)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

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

    const trimmedVehicle = vehicleLabel.trim()
    if (trimmedVehicle.length > 50) {
      setClientError('Tên / biển số xe tối đa 50 ký tự.')
      return
    }

    setClientError(null)
    createTrip.mutate(
      {
        serviceDate,
        slotKey,
        direction,
        originStopId,
        destinationStopId,
        departureTime: departureDate.toISOString(),
        capacity: parsedCapacity,
        vehicleLabel: trimmedVehicle || null,
      },
      {
        onSuccess: (created) => {
          setVehicleLabel('')
          onCreated(created)
        },
      },
    )
  }

  const errorMessage = clientError ?? (createTrip.error ? getErrorMessage(createTrip.error) : null)

  return (
    <Card className="rounded-2xl border-border/80 shadow-xs">
      <CardHeader>
        <CardTitle>Mở chuyến xe mới</CardTitle>
      </CardHeader>

      <CardContent>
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
                  disabled={createTrip.isPending}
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
              <Label htmlFor="trip-service-date">Ngày chạy *</Label>
              <Input
                id="trip-service-date"
                type="date"
                value={serviceDate}
                onChange={(event) => {
                  const nextDate = event.target.value
                  setServiceDate(nextDate)
                  onDateSync?.(nextDate)
                  if (clientError) setClientError(null)
                }}
                disabled={createTrip.isPending}
                required
              />
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="trip-departure-time">Giờ khởi hành *</Label>
              <Input
                id="trip-departure-time"
                type="time"
                value={departureClock}
                min={departureWindow.from}
                max={departureWindow.to}
                onChange={(event) => {
                  setClockInput(event.target.value)
                  if (clientError) setClientError(null)
                }}
                aria-describedby="trip-departure-hint"
                disabled={createTrip.isPending}
                required
              />
              <p id="trip-departure-hint" className="text-xs text-muted-foreground">
                Giờ cho phép: {departureWindow.from}–{departureWindow.to}
              </p>
            </div>
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="trip-slot">Khung giờ / slot *</Label>
            <Select
              value={slotKey}
              onValueChange={(value) => {
                setSlotKey(value)
                if (clientError) setClientError(null)
              }}
              disabled={createTrip.isPending}
            >
              <SelectTrigger id="trip-slot" className="w-full">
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
              <Label htmlFor="trip-origin-stop">Điểm xuất phát *</Label>
              <Select
                value={originStopId}
                onValueChange={(value) => {
                  setSelectedOriginId(value)
                  if (clientError) setClientError(null)
                }}
                disabled={stopsLoading || createTrip.isPending || originOptions.length === 0}
              >
                <SelectTrigger id="trip-origin-stop" className="w-full min-w-0">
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
              <Label htmlFor="trip-destination-stop">Điểm kết thúc *</Label>
              <Select
                value={destinationStopId}
                onValueChange={(value) => {
                  setSelectedDestinationId(value)
                  if (clientError) setClientError(null)
                }}
                disabled={stopsLoading || createTrip.isPending || destinationOptions.length === 0}
              >
                <SelectTrigger id="trip-destination-stop" className="w-full min-w-0">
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

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <div className="space-y-1.5">
              <Label htmlFor="trip-capacity">Sức chứa (ghế) *</Label>
              <Input
                id="trip-capacity"
                type="number"
                min={1}
                step={1}
                value={capacityInput}
                onChange={(event) => {
                  setCapacityInput(event.target.value)
                  if (clientError) setClientError(null)
                }}
                disabled={createTrip.isPending}
                required
              />
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="trip-vehicle-label">Tên / Biển số xe</Label>
              <Input
                id="trip-vehicle-label"
                value={vehicleLabel}
                onChange={(event) => setVehicleLabel(event.target.value)}
                placeholder="VD: F-Bus 01 (51B-123.45)"
                maxLength={50}
                disabled={createTrip.isPending}
              />
            </div>
          </div>

          <Button type="submit" size="lg" className="w-full" disabled={createTrip.isPending}>
            {createTrip.isPending ? 'Đang mở chuyến...' : 'Mở chuyến xe'}
          </Button>
        </form>
      </CardContent>
    </Card>
  )
}
