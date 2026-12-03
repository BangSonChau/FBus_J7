import { useMemo, useState } from 'react'
import { MapPin } from 'lucide-react'
import {
  CoordinatePickerMap,
  type PickerReferenceStop,
} from '@/shared/components/CoordinatePickerMap'
import { Button } from '@/shared/components/ui/button'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import { checkCoordinates } from '../coordinates'
import { useStops } from '../hooks/useStops'

interface CoordinateFieldsProps {
  idPrefix: string
  latitude: string
  longitude: string
  disabled?: boolean
  /** Id trạm đang sửa để không vẽ trùng chính nó ở nhóm tham chiếu. */
  excludeStopId?: string
  onChange: (next: { latitude: string; longitude: string }) => void
}

/** Hai ô nhập vĩ độ / kinh độ + bản đồ để bấm chọn điểm; gợi ý giá trị TP.HCM để tránh đảo hai ô. */
export function CoordinateFields({
  idPrefix,
  latitude,
  longitude,
  disabled,
  excludeStopId,
  onChange,
}: CoordinateFieldsProps) {
  const [showMap, setShowMap] = useState(false)
  const { data: stops = [] } = useStops(true)

  const referenceStops = useMemo<PickerReferenceStop[]>(
    () =>
      stops
        .filter(
          (stop) => stop.id !== excludeStopId && stop.latitude != null && stop.longitude != null,
        )
        .map((stop) => ({
          id: stop.id,
          name: stop.name,
          latitude: Number(stop.latitude),
          longitude: Number(stop.longitude),
        })),
    [stops, excludeStopId],
  )

  const check = checkCoordinates(latitude, longitude)
  const picked = check.provided && !check.error ? check : null

  return (
    <div className="space-y-1.5">
      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-1.5">
          <Label htmlFor={`${idPrefix}-latitude`}>Vĩ độ</Label>
          <Input
            id={`${idPrefix}-latitude`}
            inputMode="decimal"
            value={latitude}
            onChange={(event) => onChange({ latitude: event.target.value, longitude })}
            placeholder="VD: 10.84"
            disabled={disabled}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor={`${idPrefix}-longitude`}>Kinh độ</Label>
          <Input
            id={`${idPrefix}-longitude`}
            inputMode="decimal"
            value={longitude}
            onChange={(event) => onChange({ latitude, longitude: event.target.value })}
            placeholder="VD: 106.80"
            disabled={disabled}
          />
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-muted-foreground">
          TP.HCM khoảng 10.8 (vĩ độ), 106.7 (kinh độ). Bấm &ldquo;Chọn trên bản đồ&rdquo; rồi bấm
          vào đúng vị trí trạm.
        </p>
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={disabled}
          aria-expanded={showMap}
          onClick={() => setShowMap((open) => !open)}
        >
          <MapPin className="size-3.5" />
          <span>{showMap ? 'Ẩn bản đồ' : 'Chọn trên bản đồ'}</span>
        </Button>
      </div>

      {showMap && (
        <div className="space-y-1.5">
          <CoordinatePickerMap
            latitude={picked?.latitude}
            longitude={picked?.longitude}
            referenceStops={referenceStops}
            onPick={(lat, lng) => onChange({ latitude: lat.toFixed(5), longitude: lng.toFixed(5) })}
          />
          <p className="text-xs text-muted-foreground">
            Chấm cam là điểm đang chọn (kéo được để chỉnh), chấm xanh là các trạm đã có tọa độ.
          </p>
        </div>
      )}
    </div>
  )
}
