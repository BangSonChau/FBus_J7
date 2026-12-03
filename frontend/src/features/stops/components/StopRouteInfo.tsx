import { Route as RouteIcon } from 'lucide-react'
import { Button } from '@/shared/components/ui/button'
import { formatCoordinates, formatDistanceKm, formatDurationMinutes } from '../coordinates'
import type { Stop, StopRoute } from '../services/stop.service'

interface StopRouteInfoProps {
  stop: Stop
  route?: StopRoute
  refreshing: boolean
  /** Có một lần tính lại khác đang chạy (khóa mọi nút để không bấm trùng). */
  busy: boolean
  onRefresh: (stop: Stop) => void
}

/** Tọa độ trạm + tuyến đã lưu + nút "Tính lại tuyến" (chỉ trạm ngoài trường). */
export function StopRouteInfo({ stop, route, refreshing, busy, onRefresh }: StopRouteInfoProps) {
  const coordinates = formatCoordinates(stop.latitude, stop.longitude)

  return (
    <div className="space-y-1.5 text-xs">
      <p className={coordinates ? 'font-mono text-foreground' : 'text-muted-foreground'}>
        {coordinates ?? 'Chưa có tọa độ'}
      </p>

      {!stop.isCampus && (
        <>
          <p className="text-muted-foreground">
            {route
              ? `Tuyến: ${formatDistanceKm(route.distanceMeters)} km · khoảng ${formatDurationMinutes(route.durationSeconds)} phút`
              : 'Chưa có tuyến'}
          </p>
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={!coordinates || busy}
            onClick={() => onRefresh(stop)}
          >
            <RouteIcon className="size-3.5" />
            <span>{refreshing ? 'Đang tính...' : 'Tính lại tuyến'}</span>
          </Button>
        </>
      )}
    </div>
  )
}
