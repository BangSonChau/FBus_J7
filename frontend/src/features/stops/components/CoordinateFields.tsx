import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'

interface CoordinateFieldsProps {
  idPrefix: string
  latitude: string
  longitude: string
  disabled?: boolean
  onChange: (next: { latitude: string; longitude: string }) => void
}

/** Hai ô nhập vĩ độ / kinh độ; gợi ý giá trị TP.HCM để tránh đảo hai ô. */
export function CoordinateFields({
  idPrefix,
  latitude,
  longitude,
  disabled,
  onChange,
}: CoordinateFieldsProps) {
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
      <p className="text-xs text-muted-foreground">
        TP.HCM khoảng 10.8 (vĩ độ), 106.7 (kinh độ). Lấy trong Google Maps: bấm chuột phải vào điểm
        rồi sao chép tọa độ (vĩ độ trước, kinh độ sau).
      </p>
    </div>
  )
}
