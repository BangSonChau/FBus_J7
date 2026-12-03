import { Bus } from 'lucide-react'
import { cn } from '@/shared/lib/utils'

export interface VehicleBadgeData {
  name: string
  licensePlate: string
  color: string
}

interface VehicleBadgeProps {
  /** Xe gắn chuyến; `null`/`undefined` với chuyến cũ chưa gắn xe. */
  vehicle?: VehicleBadgeData | null
  /** `vehicleLabel` cũ, chỉ dùng khi chưa có `vehicle` (D8: chuyến vehicle_id = NULL). */
  fallbackLabel?: string | null
  className?: string
}

// `color` là chữ tự do do Admin nhập (vd "Cam", "Xanh dương"); chấm màu chỉ để nhận diện nhanh,
// tên màu luôn hiện bằng chữ nên màu lạ chỉ rơi về chấm xám (không phụ thuộc màu để phân biệt).
const COLOR_DOTS: Record<string, string> = {
  cam: '#f97316',
  trang: '#ffffff',
  den: '#1f2937',
  do: '#dc2626',
  vang: '#facc15',
  xanh: '#16a34a',
  'xanh la': '#16a34a',
  'xanh duong': '#2563eb',
  'xanh lam': '#2563eb',
  bac: '#cbd5e1',
  xam: '#9ca3af',
  tim: '#9333ea',
  hong: '#ec4899',
  nau: '#92400e',
}

function normalizeColor(color: string): string {
  return color.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/gi, 'd').toLowerCase().trim()
}

/** Biển số `font-mono font-semibold` + chấm màu + tên màu + tên xe — dùng ở thẻ chuyến, vé, điểm danh, admin. */
export function VehicleBadge({ vehicle, fallbackLabel, className }: VehicleBadgeProps) {
  if (!vehicle) {
    return fallbackLabel ? (
      <span
        className={cn('inline-flex items-center gap-1.5 text-xs text-muted-foreground', className)}
      >
        <Bus className="size-3.5 shrink-0 text-primary/70" aria-hidden />
        {fallbackLabel}
      </span>
    ) : null
  }

  const dot = COLOR_DOTS[normalizeColor(vehicle.color)] ?? '#9ca3af'

  return (
    <span
      data-testid="vehicle-badge"
      className={cn('inline-flex flex-wrap items-center gap-x-2 gap-y-1', className)}
    >
      <span className="inline-flex items-center gap-1.5 rounded-md border border-primary/30 bg-primary/10 px-2 py-0.5">
        <Bus className="size-4 shrink-0 text-primary" aria-hidden />
        <span className="font-mono text-sm font-semibold tracking-wide text-foreground">
          {vehicle.licensePlate}
        </span>
      </span>
      <span className="inline-flex items-center gap-1.5 text-xs text-muted-foreground">
        <span
          className="size-3 shrink-0 rounded-full border border-border"
          style={{ backgroundColor: dot }}
          aria-hidden
        />
        {vehicle.color}
        <span aria-hidden>·</span>
        {vehicle.name}
      </span>
    </span>
  )
}
