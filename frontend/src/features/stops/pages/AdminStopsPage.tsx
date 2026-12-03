import { useMemo, useState } from 'react'
import { AlertCircle, CheckCircle2, MapPin, Pencil, Plus, Power, Search } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { Input } from '@/shared/components/ui/input'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/shared/components/ui/table'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import { CreateStopDialog } from '../components/CreateStopDialog'
import { EditStopDialog } from '../components/EditStopDialog'
import { StopRouteInfo } from '../components/StopRouteInfo'
import { formatDistanceKm, formatDurationMinutes } from '../coordinates'
import { useRefreshStopRoute } from '../hooks/useRefreshStopRoute'
import { useStopRoutes } from '../hooks/useStopRoutes'
import { useStops } from '../hooks/useStops'
import { useUpdateStop } from '../hooks/useUpdateStop'
import type { Stop } from '../services/stop.service'

type StatusFilter = 'ALL' | 'ACTIVE' | 'INACTIVE'

const STATUS_FILTERS: { value: StatusFilter; label: string }[] = [
  { value: 'ALL', label: 'Tất cả' },
  { value: 'ACTIVE', label: 'Đang hoạt động' },
  { value: 'INACTIVE', label: 'Ngừng hoạt động' },
]

export function AdminStopsPage() {
  const [searchTerm, setSearchTerm] = useState('')
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('ALL')
  const [createOpen, setCreateOpen] = useState(false)
  const [editingStop, setEditingStop] = useState<Stop | null>(null)
  const [feedback, setFeedback] = useState<string | null>(null)

  const { data: stops = [], isLoading, error: loadError } = useStops(true)
  const updateStop = useUpdateStop()
  // Lỗi tải tuyến không chặn trang: trạm sẽ hiện "Chưa có tuyến".
  const { data: stopRoutes = [] } = useStopRoutes()
  const refreshRoute = useRefreshStopRoute()
  const routeByStopId = useMemo(
    () => new Map(stopRoutes.map((route) => [route.stopId, route])),
    [stopRoutes],
  )

  const filteredStops = useMemo(() => {
    const keyword = searchTerm.trim().toLowerCase()
    return stops.filter((stop) => {
      if (statusFilter === 'ACTIVE' && !stop.isActive) return false
      if (statusFilter === 'INACTIVE' && stop.isActive) return false
      if (!keyword) return true
      return (
        stop.code.toLowerCase().includes(keyword) ||
        stop.name.toLowerCase().includes(keyword) ||
        (stop.address?.toLowerCase().includes(keyword) ?? false)
      )
    })
  }, [stops, searchTerm, statusFilter])

  function handleToggleActive(stop: Stop) {
    setFeedback(null)
    updateStop.mutate(
      {
        stopId: stop.id,
        body: { isActive: !stop.isActive },
      },
      {
        onSuccess: (updated) => {
          setFeedback(
            updated.isActive
              ? `Đã bật lại trạm "${updated.name}".`
              : `Đã tắt hoạt động trạm "${updated.name}".`,
          )
        },
      },
    )
  }

  function handleRefreshRoute(stop: Stop) {
    setFeedback(null)
    refreshRoute.mutate(stop.id, {
      onSuccess: (route) => {
        setFeedback(
          `Đã tính lại tuyến của trạm "${stop.name}": ${formatDistanceKm(route.distanceMeters)} km, khoảng ${formatDurationMinutes(route.durationSeconds)} phút.`,
        )
      },
    })
  }

  const activeError = loadError ?? updateStop.error ?? refreshRoute.error
  const routeInfo = (stop: Stop) => (
    <StopRouteInfo
      stop={stop}
      route={routeByStopId.get(stop.id)}
      refreshing={refreshRoute.isPending && refreshRoute.variables === stop.id}
      busy={refreshRoute.isPending}
      onRefresh={handleRefreshRoute}
    />
  )

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight text-foreground">
            Quản lý điểm tập kết
          </h1>
          <p className="text-sm text-muted-foreground">
            Quản lý danh sách cơ sở và điểm đón trả cố định của tuyến F-BUS.
          </p>
        </div>

        <Button
          size="lg"
          onClick={() => {
            setFeedback(null)
            setCreateOpen(true)
          }}
        >
          <Plus className="size-4" />
          <span>Thêm trạm</span>
        </Button>
      </div>

      {feedback && (
        <div
          role="status"
          className="animate-in fade-in slide-in-from-top-2 flex items-center gap-2.5 rounded-2xl border border-primary/25 bg-orange-50/70 px-4 py-3 text-sm text-foreground shadow-xs duration-200"
        >
          <CheckCircle2 className="size-4 shrink-0 text-primary" />
          <span>{feedback}</span>
        </div>
      )}

      {activeError && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{getErrorMessage(activeError)}</span>
        </div>
      )}

      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="relative w-full sm:max-w-xs">
          <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            value={searchTerm}
            onChange={(event) => setSearchTerm(event.target.value)}
            placeholder="Tìm theo mã, tên hoặc địa chỉ..."
            aria-label="Tìm kiếm trạm"
            className="h-9 bg-background pl-9"
          />
        </div>

        <div className="inline-flex w-full items-center gap-1 rounded-xl bg-muted/70 p-1 sm:w-auto">
          {STATUS_FILTERS.map((filter) => (
            <button
              key={filter.value}
              type="button"
              onClick={() => setStatusFilter(filter.value)}
              className={cn(
                'flex-1 rounded-lg px-3 py-1.5 text-xs font-medium transition-all sm:flex-initial',
                statusFilter === filter.value
                  ? 'bg-background text-foreground shadow-xs'
                  : 'text-muted-foreground hover:text-foreground',
              )}
            >
              {filter.label}
            </button>
          ))}
        </div>
      </div>

      {isLoading ? (
        <Card>
          <CardContent className="py-12 text-center text-sm text-muted-foreground">
            Đang tải danh sách điểm tập kết...
          </CardContent>
        </Card>
      ) : filteredStops.length === 0 ? (
        <Card>
          <CardContent className="flex flex-col items-center py-12 text-center">
            <div className="mb-3 flex size-10 items-center justify-center rounded-xl bg-muted text-muted-foreground">
              <MapPin className="size-5" />
            </div>
            <p className="text-sm font-medium text-foreground">Không có điểm tập kết nào</p>
            <p className="mt-1 text-xs text-muted-foreground">
              Thử đổi bộ lọc hoặc bấm &ldquo;Thêm trạm&rdquo; để tạo điểm đón mới.
            </p>
          </CardContent>
        </Card>
      ) : (
        <>
          {/* Bảng danh sách trên máy tính */}
          <Card data-testid="stops-table" className="hidden py-0 md:block">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead className="pl-4">Mã trạm</TableHead>
                  <TableHead>Tên điểm tập kết</TableHead>
                  <TableHead>Địa chỉ</TableHead>
                  <TableHead>Loại</TableHead>
                  <TableHead>Tọa độ &amp; tuyến</TableHead>
                  <TableHead>Trạng thái</TableHead>
                  <TableHead className="pr-4 text-right">Thao tác</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {filteredStops.map((stop) => (
                  <TableRow key={stop.id} className={!stop.isActive ? 'opacity-65' : undefined}>
                    <TableCell className="pl-4 font-mono text-xs font-semibold">
                      {stop.code}
                    </TableCell>
                    <TableCell className="font-medium whitespace-normal">{stop.name}</TableCell>
                    <TableCell className="max-w-xs text-muted-foreground whitespace-normal">
                      {stop.address || '—'}
                    </TableCell>
                    <TableCell>
                      {stop.isCampus ? (
                        <Badge variant="default">Cơ sở ĐH FPT</Badge>
                      ) : (
                        <Badge variant="outline">Điểm tập kết</Badge>
                      )}
                    </TableCell>
                    <TableCell className="whitespace-normal">{routeInfo(stop)}</TableCell>
                    <TableCell>
                      {stop.isActive ? (
                        <Badge variant="secondary">Đang hoạt động</Badge>
                      ) : (
                        <Badge variant="destructive">Ngừng hoạt động</Badge>
                      )}
                    </TableCell>
                    <TableCell className="pr-4 text-right">
                      <div className="inline-flex items-center gap-1.5">
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => {
                            setFeedback(null)
                            setEditingStop(stop)
                          }}
                        >
                          <Pencil className="size-3.5" />
                          <span>Sửa</span>
                        </Button>
                        <Button
                          type="button"
                          variant={stop.isActive ? 'ghost' : 'secondary'}
                          size="sm"
                          disabled={
                            updateStop.isPending ||
                            (stop.isActive &&
                              (stop.isCampus || Number(stop.activeTripCount ?? 0) > 0))
                          }
                          title={
                            stop.isActive && stop.isCampus
                              ? 'Không thể tắt trạm cơ sở ĐH FPT'
                              : stop.isActive && Number(stop.activeTripCount ?? 0) > 0
                                ? `Đang có ${stop.activeTripCount} chuyến chưa kết thúc`
                                : undefined
                          }
                          onClick={() => handleToggleActive(stop)}
                        >
                          <Power className="size-3.5" />
                          <span>{stop.isActive ? 'Tắt' : 'Bật lại'}</span>
                        </Button>
                      </div>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Card>

          {/* Danh sách thẻ trên điện thoại */}
          <div data-testid="stops-cards" className="space-y-3 md:hidden">
            {filteredStops.map((stop) => (
              <Card
                key={stop.id}
                data-testid="stop-card"
                size="sm"
                className={!stop.isActive ? 'opacity-70' : undefined}
              >
                <CardContent className="space-y-3">
                  <div className="flex items-start justify-between gap-2">
                    <div className="space-y-1">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <span className="font-mono text-xs font-semibold text-foreground">
                          {stop.code}
                        </span>
                        {stop.isCampus ? (
                          <Badge variant="default">Cơ sở ĐH FPT</Badge>
                        ) : (
                          <Badge variant="outline">Điểm tập kết</Badge>
                        )}
                      </div>
                      <h2 className="text-sm font-medium text-foreground">{stop.name}</h2>
                    </div>
                    {stop.isActive ? (
                      <Badge variant="secondary">Đang hoạt động</Badge>
                    ) : (
                      <Badge variant="destructive">Ngừng hoạt động</Badge>
                    )}
                  </div>

                  <p className="text-xs text-muted-foreground">
                    {stop.address || 'Chưa có địa chỉ'}
                  </p>

                  {routeInfo(stop)}

                  <div className="flex items-center gap-2 border-t border-border/70 pt-2.5">
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className="flex-1"
                      onClick={() => {
                        setFeedback(null)
                        setEditingStop(stop)
                      }}
                    >
                      <Pencil className="size-3.5" />
                      <span>Sửa</span>
                    </Button>
                    <Button
                      type="button"
                      variant={stop.isActive ? 'ghost' : 'secondary'}
                      size="sm"
                      className="flex-1"
                      disabled={
                        updateStop.isPending ||
                        (stop.isActive && (stop.isCampus || Number(stop.activeTripCount ?? 0) > 0))
                      }
                      onClick={() => handleToggleActive(stop)}
                    >
                      <Power className="size-3.5" />
                      <span>{stop.isActive ? 'Tắt' : 'Bật lại'}</span>
                    </Button>
                  </div>
                </CardContent>
              </Card>
            ))}
          </div>
        </>
      )}

      <CreateStopDialog
        open={createOpen}
        onOpenChange={setCreateOpen}
        onCreated={(name) => setFeedback(`Đã thêm điểm tập kết "${name}".`)}
      />

      <EditStopDialog
        stop={editingStop}
        onOpenChange={(open) => {
          if (!open) setEditingStop(null)
        }}
        onUpdated={(name) => setFeedback(`Đã cập nhật thông tin trạm "${name}".`)}
      />
    </div>
  )
}
