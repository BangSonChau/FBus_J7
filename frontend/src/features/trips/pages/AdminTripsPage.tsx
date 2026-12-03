import { useState } from 'react'
import { AlertCircle, ArrowRight, CheckCircle2, Clock, Users } from 'lucide-react'
import { VehicleSuggestionsPanel } from '@/features/vehicles/components/VehicleSuggestionsPanel'
import { CuteBusIllustration } from '@/shared/components/CuteBusIllustration'
import { VehicleBadge } from '@/shared/components/VehicleBadge'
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
import { ApiError, getErrorMessage } from '@/shared/errorMessages'
import { CancelTripDialog } from '../components/CancelTripDialog'
import { ChangeVehicleDialog } from '../components/ChangeVehicleDialog'
import { DeleteDraftTripDialog } from '../components/DeleteDraftTripDialog'
import { EditDraftTripDialog } from '../components/EditDraftTripDialog'
import { OpenTripForm } from '../components/OpenTripForm'
import { RescheduleTripDialog } from '../components/RescheduleTripDialog'
import { SlotIcon } from '../components/SlotIcon'
import { useActiveStops } from '../hooks/useActiveStops'
import { usePublishDayTrips, usePublishTrip } from '../hooks/useDraftTripActions'
import { useTripsByDate } from '../hooks/useTripsByDate'
import {
  TRIP_STATUS_LABELS,
  formatLocalDateInput,
  formatSlotLabel,
  formatTimeVN,
  getTomorrowDateInput,
  type TripSummary,
} from '../types'

const DRAFT_BADGE_CLASS: Partial<Record<TripSummary['status'], string>> = {
  DRAFT: 'border-amber-300 bg-amber-50 text-amber-900',
}

const PUBLISH_FAILURE_LABELS: Record<string, string> = {
  WINDOW_CLOSED: 'đã quá mốc chốt danh sách (12 giờ trước giờ chạy)',
  STOP_INACTIVE: 'trạm đang tạm ngưng',
  VEHICLE_INACTIVE: 'xe đang tạm ngưng',
}

/** Công bố cả ngày lỗi ⇒ server trả `details.failures` liệt kê đủ chuyến lỗi, không chuyến nào đổi trạng thái. */
function getPublishFailures(error: unknown): { tripCode: string; reason: string }[] {
  if (!(error instanceof ApiError)) return []
  const failures = error.details?.failures
  if (!Array.isArray(failures)) return []
  return failures.flatMap((item) => {
    const { tripCode, reason } = (item ?? {}) as { tripCode?: unknown; reason?: unknown }
    return typeof tripCode === 'string' && typeof reason === 'string' ? [{ tripCode, reason }] : []
  })
}

export function AdminTripsPage() {
  const [selectedDate, setSelectedDate] = useState(getTomorrowDateInput)
  const [createdTrip, setCreatedTrip] = useState<TripSummary | null>(null)
  const [actionMessage, setActionMessage] = useState<string | null>(null)
  const [reschedulingTrip, setReschedulingTrip] = useState<TripSummary | null>(null)
  const [changingVehicleTrip, setChangingVehicleTrip] = useState<TripSummary | null>(null)
  const [cancellingTrip, setCancellingTrip] = useState<TripSummary | null>(null)
  const [editingDraft, setEditingDraft] = useState<TripSummary | null>(null)
  const [deletingDraft, setDeletingDraft] = useState<TripSummary | null>(null)
  const [publishError, setPublishError] = useState<unknown>(null)

  const { data: stops = [], isLoading: stopsLoading, error: stopsError } = useActiveStops()
  const {
    data: trips = [],
    isLoading: tripsLoading,
    error: tripsError,
  } = useTripsByDate(selectedDate, true)
  const publishTrip = usePublishTrip()
  const publishDay = usePublishDayTrips()
  const publishBusy = publishTrip.isPending || publishDay.isPending
  const draftCount = trips.filter((trip) => trip.status === 'DRAFT').length

  function handleCreated(trip: TripSummary) {
    setActionMessage(null)
    setPublishError(null)
    setCreatedTrip(trip)
    setSelectedDate(trip.serviceDate)
  }

  function startAction() {
    setActionMessage(null)
    setPublishError(null)
    setCreatedTrip(null)
  }

  function handlePublish(trip: TripSummary) {
    startAction()
    publishTrip.mutate(trip.id, {
      onSuccess: (published) => setActionMessage(`Đã công bố chuyến ${published.tripCode}.`),
      onError: setPublishError,
    })
  }

  function handlePublishDay() {
    startAction()
    publishDay.mutate(selectedDate, {
      onSuccess: ({ publishedCount }) =>
        setActionMessage(`Đã công bố ${publishedCount} bản nháp của ngày ${selectedDate}.`),
      onError: setPublishError,
    })
  }

  /** Thao tác theo trạng thái: bản nháp có Sửa / Xóa / Công bố; chuyến đã công bố giữ Đổi giờ / Hủy chuyến. */
  function renderActions(trip: TripSummary) {
    if (trip.status === 'DRAFT') {
      return (
        <>
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={publishBusy}
            onClick={() => {
              startAction()
              setEditingDraft(trip)
            }}
          >
            Sửa
          </Button>
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={publishBusy}
            onClick={() => {
              startAction()
              setDeletingDraft(trip)
            }}
            className="border-destructive/30 text-destructive hover:bg-destructive/10 hover:text-destructive"
          >
            Xóa
          </Button>
          <Button
            type="button"
            size="sm"
            disabled={publishBusy}
            onClick={() => handlePublish(trip)}
          >
            Công bố
          </Button>
        </>
      )
    }

    const isTerminal = trip.status === 'COMPLETED' || trip.status === 'CANCELLED'
    const isBoarding = trip.status === 'BOARDING'
    const scheduleLabel = trip.status === 'OPEN' ? 'Đổi giờ/sửa ghế' : 'Đổi giờ'

    return (
      <>
        {!isBoarding && (
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={isTerminal}
            onClick={() => {
              startAction()
              setReschedulingTrip(trip)
            }}
          >
            {scheduleLabel}
          </Button>
        )}
        {!isTerminal && (
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => {
              startAction()
              setChangingVehicleTrip(trip)
            }}
          >
            Đổi xe
          </Button>
        )}
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={isTerminal}
          onClick={() => {
            startAction()
            setCancellingTrip(trip)
          }}
          className="border-destructive/30 text-destructive hover:bg-destructive/10 hover:text-destructive disabled:border-border disabled:text-muted-foreground"
        >
          Hủy chuyến
        </Button>
      </>
    )
  }

  const publishFailures = getPublishFailures(publishError)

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
              {createdTrip.status === 'DRAFT' ? 'Đã lưu bản nháp' : 'Đã công bố chuyến'}:{' '}
              {createdTrip.originStop.name} → {createdTrip.destinationStop.name}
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

      {publishError !== null && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <div className="space-y-1">
            <span>{getErrorMessage(publishError)}</span>
            {publishFailures.length > 0 && (
              <ul className="list-disc pl-4 text-xs">
                {publishFailures.map((failure) => (
                  <li key={`${failure.tripCode}-${failure.reason}`}>
                    <span className="font-mono">{failure.tripCode}</span>:{' '}
                    {PUBLISH_FAILURE_LABELS[failure.reason] ?? failure.reason}
                  </li>
                ))}
              </ul>
            )}
          </div>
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
              <div className="flex flex-wrap items-center gap-2">
                <CardTitle>Chuyến xe trong ngày</CardTitle>
                <Badge variant="outline">{trips.length}</Badge>
                {draftCount > 0 && (
                  <Button type="button" size="sm" disabled={publishBusy} onClick={handlePublishDay}>
                    {publishDay.isPending
                      ? 'Đang công bố...'
                      : `Công bố tất cả bản nháp (${draftCount})`}
                  </Button>
                )}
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
                                </p>
                                <div className="mt-1 flex flex-wrap items-center gap-1.5">
                                  <VehicleBadge
                                    vehicle={trip.vehicle}
                                    fallbackLabel={trip.vehicleLabel}
                                  />
                                  {trip.vehicle && !trip.vehicle.isActive && (
                                    <Badge variant="destructive">Xe tạm ngưng — Cần đổi xe</Badge>
                                  )}
                                </div>
                              </TableCell>
                              <TableCell className="text-xs font-medium">
                                {trip.availableSeats}/{trip.capacity}
                              </TableCell>
                              <TableCell>
                                <Badge
                                  variant={trip.status === 'OPEN' ? 'secondary' : 'outline'}
                                  className={DRAFT_BADGE_CLASS[trip.status]}
                                >
                                  {TRIP_STATUS_LABELS[trip.status]}
                                </Badge>
                              </TableCell>
                              <TableCell className="pr-4 text-right">
                                <div className="inline-flex items-center gap-1.5">
                                  {renderActions(trip)}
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
                          <Badge
                            variant={trip.status === 'OPEN' ? 'secondary' : 'outline'}
                            className={DRAFT_BADGE_CLASS[trip.status]}
                          >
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

                        <div className="flex flex-wrap items-center gap-1.5">
                          <VehicleBadge vehicle={trip.vehicle} fallbackLabel={trip.vehicleLabel} />
                          {trip.vehicle && !trip.vehicle.isActive && (
                            <Badge variant="destructive">Xe tạm ngưng — Cần đổi xe</Badge>
                          )}
                        </div>

                        <div className="flex flex-wrap items-center justify-end gap-2 pt-1">
                          {renderActions(trip)}
                        </div>
                      </div>
                    ))}
                  </div>
                </>
              )}
            </CardContent>
          </Card>

          <VehicleSuggestionsPanel
            key={selectedDate}
            serviceDate={selectedDate}
            onApplied={(message) => {
              setCreatedTrip(null)
              setActionMessage(message)
            }}
          />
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
            `Đã cập nhật chuyến ${updated.tripCode} (${formatTimeVN(updated.departureTime)} · ${updated.capacity} ghế).`,
          )
        }}
      />

      <ChangeVehicleDialog
        trip={changingVehicleTrip}
        stops={stops}
        onOpenChange={(open) => {
          if (!open) setChangingVehicleTrip(null)
        }}
        onChanged={(updated) => {
          setCreatedTrip(null)
          setActionMessage(
            `Đã đổi xe cho chuyến ${updated.tripCode}${updated.vehicle ? ` sang ${updated.vehicle.licensePlate}` : ''}.`,
          )
        }}
      />

      <EditDraftTripDialog
        trip={editingDraft}
        stops={stops}
        stopsLoading={stopsLoading}
        onOpenChange={(open) => {
          if (!open) setEditingDraft(null)
        }}
        onSaved={(saved) => setActionMessage(`Đã lưu thay đổi bản nháp ${saved.tripCode}.`)}
      />

      <DeleteDraftTripDialog
        trip={deletingDraft}
        onOpenChange={(open) => {
          if (!open) setDeletingDraft(null)
        }}
        onDeleted={(deleted) => setActionMessage(`Đã xóa bản nháp ${deleted.tripCode}.`)}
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
