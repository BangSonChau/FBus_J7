import { useEffect, useMemo, useRef, type MutableRefObject } from 'react'
import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { MapContainer, Marker, Popup, TileLayer, useMap, useMapEvents } from 'react-leaflet'
import { cn } from '@/shared/lib/utils'

export interface PickerReferenceStop {
  id: string
  name: string
  latitude: number
  longitude: number
}

interface CoordinatePickerMapProps {
  /** Điểm đang chọn (nếu có). */
  latitude?: number
  longitude?: number
  /** Các trạm đã có tọa độ, vẽ nhỏ để tham chiếu khi đặt điểm mới. */
  referenceStops?: PickerReferenceStop[]
  onPick: (latitude: number, longitude: number) => void
  className?: string
}

const DEFAULT_CENTER: [number, number] = [10.8411, 106.8098]

function dotIcon(color: string, size: number, ring: string): L.DivIcon {
  return L.divIcon({
    className: '',
    iconSize: [size, size],
    iconAnchor: [size / 2, size / 2],
    popupAnchor: [0, -size / 2],
    html: `<span style="display:block;width:${size}px;height:${size}px;border-radius:9999px;background:${color};border:2.5px solid #ffffff;${ring}"></span>`,
  })
}

const SELECTED_ICON = dotIcon('#ea580c', 20, 'box-shadow:0 0 0 4px rgba(249,115,22,0.3);')
const REFERENCE_ICON = dotIcon('#0284c7', 12, '')

function ClickToPick({ onPick }: { onPick: (lat: number, lng: number) => void }) {
  useMapEvents({
    click(event) {
      onPick(event.latlng.lat, event.latlng.lng)
    },
  })
  return null
}

/** Dialog mở có hiệu ứng nên kích thước ban đầu có thể bằng 0: tính lại kích thước và đưa điểm vào giữa. */
function pointKey(lat: number, lng: number): string {
  return `${lat.toFixed(5)},${lng.toFixed(5)}`
}

/**
 * Căn bản đồ vào điểm khi mở hoặc khi tọa độ đổi do gõ tay. Điểm vừa được chọn bằng cách bấm/kéo trên
 * chính bản đồ thì **không** căn lại (tránh bản đồ nhảy và phóng to sau mỗi lần bấm).
 */
function RecenterOnPoint({
  point,
  pickedKey,
}: {
  point: [number, number] | null
  pickedKey: MutableRefObject<string | null>
}) {
  const map = useMap()
  useEffect(() => {
    const timer = window.setTimeout(() => {
      map.invalidateSize()
      if (point && pointKey(point[0], point[1]) !== pickedKey.current) {
        map.setView(point, Math.max(map.getZoom(), 15))
      }
    }, 50)
    return () => window.clearTimeout(timer)
  }, [map, point, pickedKey])
  return null
}

/** Bấm vào bản đồ (hoặc kéo marker) để chọn tọa độ trạm; bản đồ OpenStreetMap, miễn phí. */
export function CoordinatePickerMap({
  latitude,
  longitude,
  referenceStops = [],
  onPick,
  className,
}: CoordinatePickerMapProps) {
  const selected = useMemo<[number, number] | null>(
    () => (latitude !== undefined && longitude !== undefined ? [latitude, longitude] : null),
    [latitude, longitude],
  )
  const pickedKey = useRef<string | null>(null)
  const handlePick = (lat: number, lng: number) => {
    pickedKey.current = pointKey(lat, lng)
    onPick(lat, lng)
  }
  const first = referenceStops[0]
  const center: [number, number] =
    selected ?? (first ? [first.latitude, first.longitude] : DEFAULT_CENTER)

  return (
    <div
      className={cn(
        'relative h-64 w-full overflow-hidden rounded-xl border border-border bg-muted/30',
        className,
      )}
    >
      <MapContainer center={center} zoom={13} scrollWheelZoom className="h-full w-full">
        <TileLayer
          url="https://tile.openstreetmap.org/{z}/{x}/{y}.png"
          attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
        />
        <ClickToPick onPick={handlePick} />
        <RecenterOnPoint point={selected} pickedKey={pickedKey} />

        {referenceStops.map((stop) => (
          <Marker
            key={stop.id}
            position={[stop.latitude, stop.longitude]}
            icon={REFERENCE_ICON}
            interactive
          >
            <Popup>
              <span className="text-xs font-medium">{stop.name}</span>
            </Popup>
          </Marker>
        ))}

        {selected && (
          <Marker
            position={selected}
            icon={SELECTED_ICON}
            draggable
            eventHandlers={{
              dragend(event) {
                const { lat, lng } = (event.target as L.Marker).getLatLng()
                handlePick(lat, lng)
              },
            }}
          />
        )}
      </MapContainer>
    </div>
  )
}
