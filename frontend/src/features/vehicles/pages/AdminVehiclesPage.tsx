import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import {
  AlertCircle,
  AlertTriangle,
  Bus,
  CheckCircle2,
  Pencil,
  Plus,
  Power,
  Search,
} from 'lucide-react'
import { useStops } from '@/features/stops/hooks/useStops'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { Input } from '@/shared/components/ui/input'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/shared/components/ui/select'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/shared/components/ui/table'
import { getErrorMessage } from '@/shared/errorMessages'
import { VehicleFormDialog } from '../components/VehicleFormDialog'
import { useUpdateVehicle, useVehicles } from '../hooks/useVehicles'
import type { Vehicle } from '../types'

type StatusFilter = 'ALL' | 'ACTIVE' | 'INACTIVE'

/** Dòng mô tả thông số vận hành; thiếu một trong hai thì xe không tham gia gợi ý đổi xe. */
function vehicleSpecText(vehicle: Vehicle): string {
  const fuel = vehicle.fuelConsumptionLitersPer100Km
  const speed = vehicle.averageSpeedKmh
  if (fuel === null || fuel === undefined || speed === null || speed === undefined) {
    return 'Chưa khai báo thông số, không tham gia gợi ý'
  }
  return `${Number(fuel)} lít/100 km · ${Number(speed)} km/h`
}

export function AdminVehiclesPage() {
  const [searchTerm, setSearchTerm] = useState('')
  const [stopFilter, setStopFilter] = useState<string>('ALL')
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('ALL')
  const [dialogOpen, setDialogOpen] = useState(false)
  const [editingVehicle, setEditingVehicle] = useState<Vehicle | null>(null)
  const [feedback, setFeedback] = useState<string | null>(null)
  const [deactivatedWarning, setDeactivatedWarning] = useState<{
    licensePlate: string
    activeTripCount: number
  } | null>(null)

  const { data: stops = [] } = useStops(true)
  const { data: vehicles = [], isLoading, error: loadError } = useVehicles()
  const updateVehicle = useUpdateVehicle()

  const pickupStops = useMemo(() => stops.filter((s) => !s.isCampus), [stops])

  const filteredVehicles = useMemo(() => {
    const keyword = searchTerm.trim().toLowerCase()
    return vehicles.filter((v) => {
      if (statusFilter === 'ACTIVE' && !v.isActive) return false
      if (statusFilter === 'INACTIVE' && v.isActive) return false
      if (stopFilter === 'BACKUP' && !v.isBackup) return false
      if (stopFilter !== 'ALL' && stopFilter !== 'BACKUP' && v.assignedStop?.id !== stopFilter) {
        return false
      }
      if (!keyword) return true
      return (
        v.name.toLowerCase().includes(keyword) ||
        v.licensePlate.toLowerCase().includes(keyword) ||
        v.color.toLowerCase().includes(keyword)
      )
    })
  }, [vehicles, searchTerm, stopFilter, statusFilter])

  function handleToggleActive(vehicle: Vehicle) {
    setFeedback(null)
    setDeactivatedWarning(null)
    updateVehicle.mutate(
      {
        vehicleId: vehicle.id,
        body: { isActive: !vehicle.isActive },
      },
      {
        onSuccess: (updated) => {
          if (!updated.isActive) {
            setFeedback(`Đã tạm ngưng xe "${updated.name}" (${updated.licensePlate}).`)
            if (Number(updated.activeTripCount) > 0) {
              setDeactivatedWarning({
                licensePlate: updated.licensePlate,
                activeTripCount: Number(updated.activeTripCount),
              })
            }
          } else {
            setFeedback(`Đã kích hoạt lại xe "${updated.name}" (${updated.licensePlate}).`)
          }
        },
      },
    )
  }

  const activeError = loadError ?? updateVehicle.error

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight text-foreground">Quản lý đội xe</h1>
          <p className="text-sm text-muted-foreground">
            Khai báo xe tuyến cố định theo trạm hoặc xe dự phòng dùng chung cho toàn tuyến.
          </p>
        </div>

        <Button
          size="lg"
          onClick={() => {
            setFeedback(null)
            setDeactivatedWarning(null)
            setEditingVehicle(null)
            setDialogOpen(true)
          }}
        >
          <Plus className="size-4" />
          <span>Thêm xe</span>
        </Button>
      </div>

      {feedback && (
        <div
          role="status"
          className="flex items-center gap-2.5 rounded-xl border border-primary/25 bg-orange-50/70 px-4 py-3 text-sm text-foreground"
        >
          <CheckCircle2 className="size-4 shrink-0 text-primary" aria-hidden />
          <span>{feedback}</span>
        </div>
      )}

      {deactivatedWarning && (
        <div
          role="alert"
          className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-300 bg-amber-50/80 px-4 py-3 text-sm text-amber-950"
        >
          <div className="flex items-center gap-2.5">
            <AlertTriangle className="size-4 shrink-0 text-amber-600" aria-hidden />
            <span>
              Xe <strong className="font-mono">{deactivatedWarning.licensePlate}</strong> đang gắn
              vào <strong>{deactivatedWarning.activeTripCount}</strong> chuyến chưa kết thúc. Vui
              lòng đổi xe hoặc hủy chuyến bị ảnh hưởng.
            </span>
          </div>
          <Button asChild size="sm" variant="outline">
            <Link to="/admin/trips">Đi tới Quản lý chuyến</Link>
          </Button>
        </div>
      )}

      {activeError && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
          <span>{getErrorMessage(activeError)}</span>
        </div>
      )}

      <div className="flex flex-col gap-3 sm:flex-row sm:items-center">
        <div className="relative flex-1">
          <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            placeholder="Tìm theo tên xe, biển số, màu..."
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
            className="pl-9"
            aria-label="Tìm kiếm đội xe"
          />
        </div>

        <Select value={stopFilter} onValueChange={setStopFilter}>
          <SelectTrigger className="w-full sm:w-52" aria-label="Lọc theo trạm">
            <SelectValue placeholder="Tất cả trạm" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="ALL">Tất cả trạm</SelectItem>
            <SelectItem value="BACKUP">Xe dự phòng</SelectItem>
            {pickupStops.map((stop) => (
              <SelectItem key={stop.id} value={stop.id}>
                {stop.name}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>

        <Select value={statusFilter} onValueChange={(v) => setStatusFilter(v as StatusFilter)}>
          <SelectTrigger className="w-full sm:w-44" aria-label="Lọc theo trạng thái">
            <SelectValue placeholder="Trạng thái" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="ALL">Tất cả trạng thái</SelectItem>
            <SelectItem value="ACTIVE">Đang hoạt động</SelectItem>
            <SelectItem value="INACTIVE">Ngừng hoạt động</SelectItem>
          </SelectContent>
        </Select>
      </div>

      {isLoading ? (
        <Card className="p-8 text-center text-sm text-muted-foreground">
          Đang tải danh sách đội xe...
        </Card>
      ) : filteredVehicles.length === 0 ? (
        <Card className="flex flex-col items-center border-dashed p-10 text-center">
          <Bus className="mb-3 size-8 text-primary/70" aria-hidden />
          <p className="text-sm font-medium text-foreground">Chưa có xe phù hợp</p>
          <p className="mt-1 text-xs text-muted-foreground">
            Thêm xe mới hoặc thay đổi bộ lọc tìm kiếm.
          </p>
        </Card>
      ) : (
        <>
          <Card data-testid="vehicles-table" className="hidden overflow-hidden py-0 md:block">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead className="pl-4">Biển số</TableHead>
                  <TableHead>Tên xe & Màu</TableHead>
                  <TableHead>Sức chứa</TableHead>
                  <TableHead>Trạm phụ trách</TableHead>
                  <TableHead>Trạng thái</TableHead>
                  <TableHead className="pr-4 text-right">Thao tác</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {filteredVehicles.map((vehicle) => (
                  <TableRow
                    key={vehicle.id}
                    className={!vehicle.isActive ? 'opacity-65' : undefined}
                  >
                    <TableCell className="pl-4 font-mono text-xs font-semibold">
                      {vehicle.licensePlate}
                    </TableCell>
                    <TableCell>
                      <p className="font-medium text-foreground">{vehicle.name}</p>
                      <p className="text-xs text-muted-foreground">{vehicle.color}</p>
                    </TableCell>
                    <TableCell>
                      <p className="text-xs font-medium">{vehicle.capacity} ghế</p>
                      <p data-testid="vehicle-spec" className="text-xs text-muted-foreground">
                        {vehicleSpecText(vehicle)}
                      </p>
                    </TableCell>
                    <TableCell>
                      {vehicle.isBackup || !vehicle.assignedStop ? (
                        <Badge variant="outline">Dự phòng</Badge>
                      ) : (
                        <span className="text-sm text-foreground">{vehicle.assignedStop.name}</span>
                      )}
                    </TableCell>
                    <TableCell>
                      <div className="flex flex-wrap items-center gap-1.5">
                        {vehicle.isActive ? (
                          <Badge variant="secondary">Đang hoạt động</Badge>
                        ) : (
                          <Badge variant="destructive">Ngừng hoạt động</Badge>
                        )}
                        {Number(vehicle.activeTripCount) > 0 && (
                          <Badge variant="outline" className="text-[11px]">
                            {vehicle.activeTripCount} chuyến
                          </Badge>
                        )}
                      </div>
                    </TableCell>
                    <TableCell className="pr-4 text-right">
                      <div className="inline-flex items-center gap-1.5">
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => {
                            setFeedback(null)
                            setDeactivatedWarning(null)
                            setEditingVehicle(vehicle)
                            setDialogOpen(true)
                          }}
                        >
                          <Pencil className="size-3.5" />
                          <span>Sửa</span>
                        </Button>
                        <Button
                          type="button"
                          variant={vehicle.isActive ? 'ghost' : 'secondary'}
                          size="sm"
                          disabled={updateVehicle.isPending}
                          onClick={() => handleToggleActive(vehicle)}
                        >
                          <Power className="size-3.5" />
                          <span>{vehicle.isActive ? 'Tắt' : 'Bật lại'}</span>
                        </Button>
                      </div>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Card>

          <div data-testid="vehicles-cards" className="space-y-3 md:hidden">
            {filteredVehicles.map((vehicle) => (
              <Card
                key={vehicle.id}
                data-testid="vehicle-card"
                size="sm"
                className={!vehicle.isActive ? 'opacity-70' : undefined}
              >
                <CardContent className="space-y-3">
                  <div className="flex items-start justify-between gap-2">
                    <div className="space-y-1">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <span className="font-mono text-xs font-semibold text-foreground">
                          {vehicle.licensePlate}
                        </span>
                        {vehicle.isBackup || !vehicle.assignedStop ? (
                          <Badge variant="outline">Dự phòng</Badge>
                        ) : (
                          <Badge variant="outline">{vehicle.assignedStop.name}</Badge>
                        )}
                      </div>
                      <h2 className="text-sm font-medium text-foreground">
                        {vehicle.name} · {vehicle.color} ({vehicle.capacity} ghế)
                      </h2>
                      <p data-testid="vehicle-spec" className="text-xs text-muted-foreground">
                        {vehicleSpecText(vehicle)}
                      </p>
                    </div>
                    {vehicle.isActive ? (
                      <Badge variant="secondary">Đang hoạt động</Badge>
                    ) : (
                      <Badge variant="destructive">Ngừng hoạt động</Badge>
                    )}
                  </div>

                  <div className="flex items-center gap-2 border-t border-border/70 pt-2.5">
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className="flex-1"
                      onClick={() => {
                        setFeedback(null)
                        setDeactivatedWarning(null)
                        setEditingVehicle(vehicle)
                        setDialogOpen(true)
                      }}
                    >
                      <Pencil className="size-3.5" />
                      <span>Sửa</span>
                    </Button>
                    <Button
                      type="button"
                      variant={vehicle.isActive ? 'ghost' : 'secondary'}
                      size="sm"
                      className="flex-1"
                      disabled={updateVehicle.isPending}
                      onClick={() => handleToggleActive(vehicle)}
                    >
                      <Power className="size-3.5" />
                      <span>{vehicle.isActive ? 'Tắt' : 'Bật lại'}</span>
                    </Button>
                  </div>
                </CardContent>
              </Card>
            ))}
          </div>
        </>
      )}

      <VehicleFormDialog
        open={dialogOpen}
        vehicle={editingVehicle}
        stops={stops}
        onOpenChange={setDialogOpen}
        onSaved={(msg) => setFeedback(msg)}
      />
    </div>
  )
}
