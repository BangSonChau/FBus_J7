import { useEffect, useMemo } from 'react'
import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { MapContainer, Marker, Polyline, Popup, TileLayer, useMap } from 'react-leaflet'
import { cn } from '@/shared/lib/utils'

export interface MapStop {
  id: string
  name: string
  latitude: number
  longitude: number
  isCampus: boolean
}

export interface MapRoute {
  stopId: string
  distanceMeters: number
  durationSeconds: number
  geometry: [number, number][]
  computedAt?: string
}

interface RouteMapProps {
  stops: MapStop[]
  routes: MapRoute[]
  highlightStopId?: string
  className?: string
}

const DEFAULT_CENTER: [number, number] = [10.8411, 106.8098]

function createStopMarkerIcon(isCampus: boolean, isHighlighted: boolean): L.DivIcon {
  const bg = isCampus ? '#ea580c' : isHighlighted ? '#f97316' : '#0284c7'
  const ring = isHighlighted || isCampus ? 'box-shadow: 0 0 0 4px rgba(249,115,22,0.28);' : ''
  const size = isCampus || isHighlighted ? 18 : 14

  return L.divIcon({
    className: '',
    iconSize: [size, size],
    iconAnchor: [size / 2, size / 2],
    popupAnchor: [0, -size / 2],
    html: `<span style="display:block;width:${size}px;height:${size}px;border-radius:9999px;background:${bg};border:2.5px solid #ffffff;${ring}"></span>`,
  })
}

function FitBoundsController({
  points,
  highlightStopId,
}: {
  points: [number, number][]
  highlightStopId?: string
}) {
  const map = useMap()

  useEffect(() => {
    const timer = window.setTimeout(() => {
      map.invalidateSize()
      if (points.length >= 2) {
        map.fitBounds(points, { padding: [28, 28], maxZoom: 15 })
      } else if (points.length === 1) {
        map.setView(points[0], 14)
      }
    }, 50)
    return () => window.clearTimeout(timer)
  }, [map, points, highlightStopId])

  return null
}

export function RouteMap({ stops, routes, highlightStopId, className }: RouteMapProps) {
  const polylines = useMemo(
    () =>
      routes
        .filter((route) => route.geometry.length >= 2)
        .map((route) => ({
          stopId: route.stopId,
          positions: route.geometry.map(([lng, lat]) => [lat, lng] as [number, number]),
        })),
    [routes],
  )

  const allPoints = useMemo(() => {
    const pts: [number, number][] = stops.map((s) => [s.latitude, s.longitude])
    for (const line of polylines) {
      pts.push(...line.positions)
    }
    return pts
  }, [stops, polylines])

  const initialCenter = allPoints[0] ?? DEFAULT_CENTER

  return (
    <div
      className={cn(
        'relative h-72 w-full overflow-hidden rounded-xl border border-border bg-muted/30',
        className,
      )}
    >
      <MapContainer
        center={initialCenter}
        zoom={13}
        scrollWheelZoom={false}
        className="h-full w-full"
      >
        <TileLayer
          url="https://tile.openstreetmap.org/{z}/{x}/{y}.png"
          attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
        />
        <FitBoundsController points={allPoints} highlightStopId={highlightStopId} />

        {polylines.map((line) => (
          <Polyline
            key={line.stopId}
            positions={line.positions}
            pathOptions={{
              color: line.stopId === highlightStopId ? '#ea580c' : '#3b82f6',
              weight: line.stopId === highlightStopId ? 5 : 3.5,
              opacity: 0.9,
            }}
          />
        ))}

        {stops.map((stop) => (
          <Marker
            key={stop.id}
            position={[stop.latitude, stop.longitude]}
            icon={createStopMarkerIcon(stop.isCampus, stop.id === highlightStopId)}
          >
            <Popup>
              <span className="text-xs font-medium">{stop.name}</span>
            </Popup>
          </Marker>
        ))}
      </MapContainer>
    </div>
  )
}
