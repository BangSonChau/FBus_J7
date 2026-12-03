import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { AlertCircle, ArrowLeft, CheckCircle2, Loader2, Users } from 'lucide-react'
import { BOOKING_STATUS_LABELS, TRIP_STATUS_LABELS } from '@/features/trips/types'
import { VehicleBadge } from '@/shared/components/VehicleBadge'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/components/ui/card'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import { CompleteTripDialog } from '../components/CompleteTripDialog'
import { useCompleteTrip, useSetAttendance, useStartBoarding } from '../hooks/useBoardingActions'
import { useCoordinatorRoster } from '../hooks/useCoordinatorRoster'
import type { AttendanceStatus } from '../types'

const STATUS_STYLE: Record<string, string> = {
  CONFIRMED: 'bg-emerald-100 text-emerald-800',
  BOARDED: 'bg-sky-100 text-sky-800',
  NO_SHOW: 'bg-destructive/10 text-destructive',
  WAITLISTED: 'bg-amber-100 text-amber-800',
}

export function CoordinatorRosterPage() {
  const { tripId } = useParams()
  const { data, isLoading, error } = useCoordinatorRoster(tripId)
  const startBoarding = useStartBoarding(tripId ?? '')
  const setAttendance = useSetAttendance(tripId ?? '')
  const completeTrip = useCompleteTrip(tripId ?? '')
  const [completeOpen, setCompleteOpen] = useState(false)
  const [actionError, setActionError] = useState<string | null>(null)

  // Một thao tác chạy tại một thời điểm: chặn bấm trùng và tránh điểm danh chồng nhau.
  const busy = startBoarding.isPending || setAttendance.isPending || completeTrip.isPending

  function handleStartBoarding() {
    setActionError(null)
    startBoarding.mutate(undefined, { onError: (err) => setActionError(getErrorMessage(err)) })
  }

  function handleAttendance(bookingId: string, status: AttendanceStatus) {
    setActionError(null)
    setAttendance.mutate(
      { bookingId, status },
      { onError: (err) => setActionError(getErrorMessage(err)) },
    )
  }

  function handleComplete() {
    completeTrip.mutate(undefined, {
      onSuccess: () => setCompleteOpen(false),
      onError: (err) => setActionError(getErrorMessage(err)),
    })
  }

  return (
    <section className="space-y-6">
      <div>
        <Button asChild variant="ghost" size="sm" className="-ml-2 text-muted-foreground">
          <Link to="/coordinator">
            <ArrowLeft className="size-4" aria-hidden />
            <span>Quay lại danh sách chuyến</span>
          </Link>
        </Button>
      </div>

      {isLoading ? (
        <div className="flex items-center justify-center gap-2 rounded-2xl border border-border/80 bg-card px-4 py-12 text-sm text-muted-foreground">
          <Loader2 className="size-5 animate-spin" aria-label="Đang tải" />
          <span>Đang tải danh sách hành khách...</span>
        </div>
      ) : error ? (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
          <span>{getErrorMessage(error)}</span>
        </div>
      ) : !data ? null : (
        <>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="space-y-1">
              <div className="flex items-center gap-2">
                <h1 className="font-mono text-xl font-semibold tracking-tight text-foreground">
                  {data.trip.tripCode}
                </h1>
                <Badge variant="secondary">{TRIP_STATUS_LABELS[data.trip.status]}</Badge>
              </div>
              <VehicleBadge vehicle={data.trip.vehicle} />
              <p className="text-sm text-muted-foreground">
                {data.trip.status === 'BOARDING'
                  ? 'Đang đón khách: bấm Lên xe hoặc Vắng cho từng sinh viên.'
                  : data.trip.status === 'LOCKED'
                    ? 'Danh sách đã chốt. Bấm Bắt đầu đón khách khi xe tới bến.'
                    : data.trip.status === 'COMPLETED'
                      ? 'Chuyến đã hoàn tất, không thể điểm danh thêm.'
                      : 'Danh sách hành khách tách biệt (chỉ xem).'}
              </p>
            </div>

            {data.trip.status === 'LOCKED' && (
              <Button type="button" size="lg" onClick={handleStartBoarding} disabled={busy}>
                {startBoarding.isPending ? 'Đang bắt đầu...' : 'Bắt đầu đón khách'}
              </Button>
            )}
            {data.trip.status === 'BOARDING' && (
              <Button
                type="button"
                size="lg"
                variant="destructive"
                onClick={() => {
                  setActionError(null)
                  completeTrip.reset()
                  setCompleteOpen(true)
                }}
                disabled={busy}
              >
                Hoàn tất chuyến
              </Button>
            )}
          </div>

          {actionError && (
            <div
              role="alert"
              className="flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
            >
              <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
              <span>{actionError}</span>
            </div>
          )}

          {(Number(data.trip.boardedCount) > Number(data.trip.confirmedCount) ||
            Number(data.trip.confirmedCount) > Number(data.trip.capacity)) && (
            <div
              role="alert"
              className="flex items-start gap-2.5 rounded-2xl border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900"
            >
              <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
              <span>
                Số liệu đối chiếu bất thường (lên xe &gt; có chỗ hoặc có chỗ &gt; sức chứa). Hãy tải
                lại trang và báo quản trị viên.
              </span>
            </div>
          )}

          {data.trip.status === 'COMPLETED' && (
            <div
              data-testid="trip-summary"
              className="flex flex-wrap items-center gap-x-6 gap-y-1 rounded-2xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900"
            >
              <span className="flex items-center gap-2 font-semibold">
                <CheckCircle2 className="size-4" aria-hidden />
                Tổng kết chuyến
              </span>
              <span>
                Lên xe: <strong className="tabular-nums">{data.trip.boardedCount}</strong>
              </span>
              <span>
                Vắng mặt: <strong className="tabular-nums">{data.trip.noShowCount}</strong>
              </span>
              <span>
                Sức chứa: <strong className="tabular-nums">{data.trip.capacity}</strong>
              </span>
            </div>
          )}

          <div className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-primary/30 bg-orange-50/60 px-4 py-3">
            <span className="text-sm font-medium text-foreground">Đối chiếu sức chứa</span>
            <span
              data-testid="reconcile"
              className="text-2xl font-bold text-foreground tabular-nums"
              aria-label={`Đã lên xe ${data.trip.boardedCount} trên ${data.trip.confirmedCount} có chỗ, sức chứa ${data.trip.capacity}`}
            >
              {data.trip.boardedCount} / {data.trip.confirmedCount} / {data.trip.capacity}
            </span>
            <span className="w-full text-xs text-muted-foreground sm:w-auto">
              đã lên xe / có chỗ / sức chứa
            </span>
          </div>

          <div className="grid grid-cols-2 gap-3 sm:grid-cols-5">
            {(
              [
                { label: 'Đã có chỗ', value: data.trip.confirmedCount },
                { label: 'Đã lên xe', value: data.trip.boardedCount },
                { label: 'Vắng mặt', value: data.trip.noShowCount },
                { label: 'Hàng chờ', value: data.trip.waitlistCount },
                { label: 'Sức chứa', value: data.trip.capacity },
              ] as const
            ).map((stat) => (
              <Card key={stat.label} size="sm" className="rounded-2xl border-border/80 shadow-xs">
                <CardContent className="space-y-0.5 pt-3">
                  <p className="text-xs text-muted-foreground">{stat.label}</p>
                  <p className="text-2xl font-bold text-foreground tabular-nums">{stat.value}</p>
                </CardContent>
              </Card>
            ))}
          </div>

          <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
            {/* Danh sách có chỗ */}
            <Card className="rounded-2xl border-border/80 shadow-xs">
              <CardHeader className="border-b border-border/70">
                <div className="flex items-center justify-between gap-2">
                  <CardTitle className="flex items-center gap-2 text-base">
                    <Users className="size-4 text-primary" aria-hidden />
                    <span>Danh sách có chỗ</span>
                  </CardTitle>
                  <Badge variant="outline">{data.confirmedList.length} sinh viên</Badge>
                </div>
              </CardHeader>
              <CardContent className="pt-4">
                {data.confirmedList.length === 0 ? (
                  <p className="py-6 text-center text-sm text-muted-foreground">
                    Chưa có sinh viên nào có chỗ trên chuyến này.
                  </p>
                ) : (
                  <ul className="divide-y divide-border/60">
                    {data.confirmedList.map((ticket) => (
                      <li
                        key={ticket.bookingId}
                        className="flex flex-wrap items-center justify-between gap-2 py-2.5"
                      >
                        <div className="min-w-0">
                          <p className="text-sm font-medium text-foreground">{ticket.fullName}</p>
                          <p className="font-mono text-xs text-muted-foreground">
                            {ticket.studentCode ?? '—'}
                          </p>
                        </div>
                        <div className="flex flex-wrap items-center gap-2">
                          <Badge
                            className={cn(
                              'text-xs font-medium',
                              STATUS_STYLE[ticket.status] ?? 'bg-muted text-muted-foreground',
                            )}
                          >
                            {BOOKING_STATUS_LABELS[ticket.status]}
                          </Badge>
                          {data.trip.status === 'BOARDING' && (
                            <div className="flex items-center gap-1.5">
                              <Button
                                type="button"
                                size="sm"
                                variant={ticket.status === 'BOARDED' ? 'default' : 'outline'}
                                aria-label={`Đánh dấu ${ticket.fullName} đã lên xe`}
                                disabled={busy || ticket.status === 'BOARDED'}
                                onClick={() => handleAttendance(ticket.bookingId, 'BOARDED')}
                              >
                                Lên xe
                              </Button>
                              <Button
                                type="button"
                                size="sm"
                                variant={ticket.status === 'NO_SHOW' ? 'destructive' : 'outline'}
                                aria-label={`Đánh dấu ${ticket.fullName} vắng mặt`}
                                disabled={busy || ticket.status === 'NO_SHOW'}
                                onClick={() => handleAttendance(ticket.bookingId, 'NO_SHOW')}
                              >
                                Vắng
                              </Button>
                              {ticket.status !== 'CONFIRMED' && (
                                <Button
                                  type="button"
                                  size="sm"
                                  variant="ghost"
                                  aria-label={`Hoàn tác điểm danh của ${ticket.fullName}`}
                                  disabled={busy}
                                  onClick={() => handleAttendance(ticket.bookingId, 'CONFIRMED')}
                                >
                                  Hoàn tác
                                </Button>
                              )}
                            </div>
                          )}
                        </div>
                      </li>
                    ))}
                  </ul>
                )}
              </CardContent>
            </Card>

            {/* Danh sách chờ */}
            <Card className="rounded-2xl border-border/80 shadow-xs">
              <CardHeader className="border-b border-border/70">
                <div className="flex items-center justify-between gap-2">
                  <CardTitle className="flex items-center gap-2 text-base">
                    <Users className="size-4 text-amber-600" aria-hidden />
                    <span>Danh sách chờ</span>
                  </CardTitle>
                  <Badge variant="outline">{data.waitlist.length} sinh viên</Badge>
                </div>
              </CardHeader>
              <CardContent className="pt-4">
                {data.waitlist.length === 0 ? (
                  <p className="py-6 text-center text-sm text-muted-foreground">
                    Không có sinh viên nào trong hàng chờ.
                  </p>
                ) : (
                  <ul className="divide-y divide-border/60">
                    {data.waitlist.map((item) => (
                      <li
                        key={item.bookingId}
                        className="flex flex-wrap items-center justify-between gap-2 py-2.5"
                      >
                        <div className="flex min-w-0 items-center gap-2.5">
                          <span className="flex size-7 shrink-0 items-center justify-center rounded-full bg-amber-100 text-xs font-semibold text-amber-800 tabular-nums">
                            #{item.waitlistPosition}
                          </span>
                          <div className="min-w-0">
                            <p className="text-sm font-medium text-foreground">{item.fullName}</p>
                            <p className="font-mono text-xs text-muted-foreground">
                              {item.studentCode ?? '—'}
                            </p>
                          </div>
                        </div>
                        <Badge
                          className={cn(
                            'text-xs font-medium',
                            STATUS_STYLE[item.status] ?? 'bg-muted text-muted-foreground',
                          )}
                        >
                          {BOOKING_STATUS_LABELS[item.status]}
                        </Badge>
                      </li>
                    ))}
                  </ul>
                )}
              </CardContent>
            </Card>
          </div>

          <CompleteTripDialog
            open={completeOpen}
            tripCode={data.trip.tripCode}
            boardedCount={Number(data.trip.boardedCount)}
            willBeNoShowCount={
              data.confirmedList.filter((ticket) => ticket.status === 'CONFIRMED').length
            }
            isPending={completeTrip.isPending}
            errorMessage={completeTrip.error ? getErrorMessage(completeTrip.error) : null}
            onOpenChange={setCompleteOpen}
            onConfirm={handleComplete}
          />
        </>
      )}
    </section>
  )
}
