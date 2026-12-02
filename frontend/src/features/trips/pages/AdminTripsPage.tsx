import { useState } from 'react'
import { AlertCircle, ArrowRight, CheckCircle2, Clock, Users } from 'lucide-react'
import { CuteBusIllustration } from '@/shared/components/CuteBusIllustration'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/components/ui/card'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/shared/components/ui/table'
import { getErrorMessage } from '@/shared/errorMessages'
import { CancelTripDialog } from '../components/CancelTripDialog'
import { OpenTripForm } from '../components/OpenTripForm'
import { RescheduleTripDialog } from '../components/RescheduleTripDialog'
import { SlotIcon } from '../components/SlotIcon'
import { useActiveStops } from '../hooks/useActiveStops'
import { useTripsByDate } from '../hooks/useTripsByDate'
import {
  TRIP_STATUS_LABELS,
  formatLocalDateInput,
  formatSlotLabel,
  formatTimeVN,
  getTomorrowDateInput,
  type TripSummary,
} from '../types'

export function AdminTripsPage() {
  const [selectedDate, setSelectedDate] = useState(getTomorrowDateInput)
  const [createdTrip, setCreatedTrip] = useState<TripSummary | null>(null)
  const [actionMessage, setActionMessage] = useState<string | null>(null)
  const [reschedulingTrip, setReschedulingTrip] = useState<TripSummary | null>(null)
  const [cancellingTrip, setCancellingTrip] = useState<TripSummary | null>(null)

  const { data: stops = [], isLoading: stopsLoading, error: stopsError } = useActiveStops()
  const {
    data: trips = [],
    isLoading: tripsLoading,
    error: tripsError,
  } = useTripsByDate(selectedDate)

  function handleCreated(trip: TripSummary) {
    setActionMessage(null)
    setCreatedTrip(trip)
    setSelectedDate(trip.serviceDate)
  }

  const loadError = stopsError ?? tripsError
  const [todayDate] = useState(() => formatLocalDateInput(new Date()))
  const [tomorrowDate] = useState(getTomorrowDateInput)

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight text-foreground">
          Mở & theo dõi chuyến xe
        </h1>
      </div>

      {createdTrip && (
        <div
          role="status"
          className="animate-in fade-in slide-in-from-top-2 flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-primary/25 bg-orange-50/70 px-4 py-3 text-sm text-foreground shadow-xs duration-200"
        >
          <div className="flex items-center gap-2.5">
            <CheckCircle2 className="size-4 shrink-0 text-primary" />
            <span>
              Đã mở chuyến thành công: {createdTrip.originStop.name} →{' '}
              {createdTrip.destinationStop.name}
            </span>
          </div>
          <Badge variant="secondary" className="font-mono text-xs">
            Mã chuyến: {createdTrip.tripCode}
          </Badge>
        </div>
      )}

      {actionMessage && (
        <div
          role="status"
          className="animate-in fade-in slide-in-from-top-2 flex items-center gap-2.5 rounded-2xl border border-primary/25 bg-orange-50/70 px-4 py-3 text-sm text-foreground shadow-xs duration-200"
        >
          <CheckCircle2 className="size-4 shrink-0 text-primary" />
          <span>{actionMessage}</span>
        </div>
      )}

      {loadError && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{getErrorMessage(loadError)}</span>
        </div>
      )}

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-12 lg:items-start">
        <div className="lg:col-span-5">
          <OpenTripForm
            stops={stops}
            stopsLoading={stopsLoading}
            onDateSync={setSelectedDate}
            onCreated={handleCreated}
          />
        </div>

        <div className="space-y-4 lg:col-span-7">
          <Card className="rounded-2xl border-border/80 shadow-xs">
            <CardHeader className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
              <div className="flex items-center gap-2">
                <CardTitle>Chuyến xe trong ngày</CardTitle>
                <Badge variant="outline">{trips.length}</Badge>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <div className="flex items-center gap-1">
                  <button
                    type="button"
                    onClick={() => setSelectedDate(todayDate)}
                    className={`rounded-lg px-2.5 py-1 text-xs font-medium transition-colors ${
                      selectedDate === todayDate
                        ? 'bg-primary text-primary-foreground'
                        : 'bg-muted text-muted-foreground hover:text-foreground'
                    }`}
                  >
                    Hôm nay
                  </button>
                  <button
                    type="button"
                    onClick={() => setSelectedDate(tomorrowDate)}
                    className={`rounded-lg px-2.5 py-1 text-xs font-medium transition-colors ${
                      selectedDate === tomorrowDate
                        ? 'bg-primary text-primary-foreground'
                        : 'bg-muted text-muted-foreground hover:text-foreground'
                    }`}
                  >
                    Ngày mai
                  </button>
                </div>
                <Label htmlFor="filter-trips-date" className="sr-only">
                  Lọc danh sách chuyến theo ngày
                </Label>
                <Input
                  id="filter-trips-date"
                  type="date"
                  value={selectedDate}
                  onChange={(event) => setSelectedDate(event.target.value)}
                  className="h-8 w-full bg-background sm:w-40"
                />
              </div>
            </CardHeader>

            <CardContent className="p-0">
              {tripsLoading ? (
                <div className="px-6 py-12 text-center text-sm text-muted-foreground">
                  Đang tải danh sách chuyến...
                </div>
              ) : trips.length === 0 ? (
                <div className="flex flex-col items-center px-6 py-12 text-center">
                  <CuteBusIllustration className="mb-3" />
                  <p className="text-sm font-medium text-foreground">
                    Chưa có chuyến nào trong ngày này
                  </p>
                  <p className="mt-1 text-xs text-muted-foreground">
                    Dùng biểu mẫu bên cạnh để mở chuyến xe mới cho ngày đã chọn.
                  </p>
                </div>
              ) : (
                <>
                  {/* Bảng trên máy tính */}
                  <div data-testid="admin-trips-table" className="hidden md:block">
                    <Table>
                      <TableHeader>
                        <TableRow>
                          <TableHead className="pl-4">Mã chuyến</TableHead>
                          <TableHead>Tuyến & Giờ</TableHead>
                          <TableHead>Ghế</TableHead>
                          <TableHead>Trạng thái</TableHead>
                          <TableHead className="pr-4 text-right">Thao tác</TableHead>
                        </TableRow>
                      </TableHeader>
                      <TableBody>
                        {trips.map((trip) => {
                          const isTerminal =
                            trip.status === 'COMPLETED' || trip.status === 'CANCELLED'
                          return (
                            <TableRow key={trip.id} className="hover:bg-orange-50/40">
                              <TableCell className="pl-4 align-top">
                                <p className="font-mono text-xs font-semibold text-foreground">
                                  {trip.tripCode}
                                </p>
                                <p className="mt-0.5 flex items-center gap-1 text-xs text-muted-foreground">
                                  <SlotIcon
                                    slotKey={trip.slotKey}
                                    className="size-3 text-primary"
                                  />
                                  <span>{formatSlotLabel(trip.slotKey)}</span>
                                </p>
                              </TableCell>
                              <TableCell className="whitespace-normal">
                                <p className="text-sm font-medium text-foreground">
                                  {trip.originStop.name} → {trip.destinationStop.name}
                                </p>
                                <p className="mt-0.5 text-xs text-muted-foreground">
                                  {formatTimeVN(trip.departureTime)}
                                  {trip.vehicleLabel ? ` · ${trip.vehicleLabel}` : ''}
                                </p>
                              </TableCell>
                              <TableCell className="text-xs font-medium">
                                {trip.availableSeats}/{trip.capacity}
                              </TableCell>
                              <TableCell>
                                <Badge variant={trip.status === 'OPEN' ? 'secondary' : 'outline'}>
                                  {TRIP_STATUS_LABELS[trip.status]}
                                </Badge>
                              </TableCell>
                              <TableCell className="pr-4 text-right">
                                <div className="inline-flex items-center gap-1.5">
                                  <Button
                                    type="button"
                                    variant="outline"
                                    size="sm"
                                    disabled={isTerminal}
                                    onClick={() => {
                                      setActionMessage(null)
                                      setReschedulingTrip(trip)
                                    }}
                                  >
                                    Đổi giờ
                                  </Button>
                                  <Button
                                    type="button"
                                    variant="outline"
                                    size="sm"
                                    disabled={isTerminal}
                                    onClick={() => {
                                      setActionMessage(null)
                                      setCancellingTrip(trip)
                                    }}
                                    className="border-destructive/30 text-destructive hover:bg-destructive/10 hover:text-destructive disabled:border-border disabled:text-muted-foreground"
                                  >
                                    Hủy chuyến
                                  </Button>
                                </div>
                              </TableCell>
                            </TableRow>
                          )
                        })}
                      </TableBody>
                    </Table>
                  </div>

                  {/* Thẻ trên điện thoại */}
                  <div data-testid="admin-trips-cards" className="space-y-3 p-4 md:hidden">
                    {trips.map((trip) => (
                      <div
                        key={trip.id}
                        data-testid="admin-trip-card"
                        className="space-y-2 rounded-xl border border-border/80 bg-background p-3.5"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-mono text-xs font-semibold text-foreground">
                            {trip.tripCode}
                          </span>
                          <Badge variant={trip.status === 'OPEN' ? 'secondary' : 'outline'}>
                            {TRIP_STATUS_LABELS[trip.status]}
                          </Badge>
                        </div>

                        <p className="flex flex-wrap items-center gap-1.5 text-sm font-medium text-foreground">
                          <span>{trip.originStop.name}</span>
                          <ArrowRight className="size-3.5 text-muted-foreground" />
                          <span>{trip.destinationStop.name}</span>
                        </p>

                        <div className="flex flex-wrap items-center gap-3 text-xs text-muted-foreground">
                          <span className="inline-flex items-center gap-1">
                            <Clock className="size-3.5" />
                            {formatTimeVN(trip.departureTime)} · {formatSlotLabel(trip.slotKey)}
                          </span>
                          <span className="inline-flex items-center gap-1">
                            <Users className="size-3.5" />
                            {trip.availableSeats}/{trip.capacity} ghế
                          </span>
                        </div>

                        {trip.vehicleLabel && (
                          <p className="text-xs text-muted-foreground">Xe: {trip.vehicleLabel}</p>
                        )}

                        <div className="flex flex-wrap items-center justify-end gap-2 pt-1">
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            disabled={trip.status === 'COMPLETED' || trip.status === 'CANCELLED'}
                            onClick={() => {
                              setActionMessage(null)
                              setReschedulingTrip(trip)
                            }}
                          >
                            Đổi giờ
                          </Button>
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            disabled={trip.status === 'COMPLETED' || trip.status === 'CANCELLED'}
                            onClick={() => {
                              setActionMessage(null)
                              setCancellingTrip(trip)
                            }}
                            className="border-destructive/30 text-destructive hover:bg-destructive/10 hover:text-destructive disabled:border-border disabled:text-muted-foreground"
                          >
                            Hủy chuyến
                          </Button>
                        </div>
                      </div>
                    ))}
                  </div>
                </>
              )}
            </CardContent>
          </Card>
        </div>
      </div>

      <RescheduleTripDialog
        trip={reschedulingTrip}
        onOpenChange={(open) => {
          if (!open) setReschedulingTrip(null)
        }}
        onRescheduled={(updated) => {
          setCreatedTrip(null)
          setActionMessage(
            `Đã đổi giờ chuyến ${updated.tripCode} sang ${formatTimeVN(updated.departureTime)}.`,
          )
        }}
      />

      <CancelTripDialog
        trip={cancellingTrip}
        onOpenChange={(open) => {
          if (!open) setCancellingTrip(null)
        }}
        onCancelled={(cancelled) => {
          setCreatedTrip(null)
          setActionMessage(`Đã hủy chuyến ${cancelled.tripCode}.`)
        }}
      />
    </div>
  )
}
