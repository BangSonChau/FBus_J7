/** Phân tích và kiểm tra tọa độ trạm nhập từ form (BR-28). Chấp nhận dấu phẩy thập phân ("10,8"). */

export interface CoordinateCheck {
  /** Có nhập tọa độ hay không (cả hai ô trống nghĩa là không nhập). */
  provided: boolean
  latitude?: number
  longitude?: number
  error?: string
}

function parse(raw: string): number {
  const text = raw.trim().replace(',', '.')
  return text === '' ? Number.NaN : Number(text)
}

export function checkCoordinates(latRaw: string, lngRaw: string): CoordinateCheck {
  const hasLat = latRaw.trim() !== ''
  const hasLng = lngRaw.trim() !== ''

  if (!hasLat && !hasLng) return { provided: false }

  if (hasLat !== hasLng) {
    return {
      provided: true,
      error: 'Vui lòng nhập cả vĩ độ và kinh độ (hoặc để trống cả hai).',
    }
  }

  const latitude = parse(latRaw)
  const longitude = parse(lngRaw)
  if (!Number.isFinite(latitude) || !Number.isFinite(longitude)) {
    return { provided: true, error: 'Vĩ độ và kinh độ phải là số (ví dụ 10.84 và 106.80).' }
  }

  if (latitude < -90 || latitude > 90) {
    return {
      provided: true,
      error:
        'Vĩ độ phải từ -90 đến 90 (TP.HCM khoảng 10.8). Có thể bạn đã nhập nhầm vĩ độ với kinh độ.',
    }
  }

  if (longitude < -180 || longitude > 180) {
    return { provided: true, error: 'Kinh độ phải từ -180 đến 180 (TP.HCM khoảng 106.7).' }
  }

  return { provided: true, latitude, longitude }
}

export function coordinateToInput(value: number | string | null | undefined): string {
  return value === null || value === undefined ? '' : String(Number(value))
}

export function formatCoordinates(
  latitude: number | string | null | undefined,
  longitude: number | string | null | undefined,
): string | null {
  if (
    latitude === null ||
    latitude === undefined ||
    longitude === null ||
    longitude === undefined
  ) {
    return null
  }
  return `${Number(latitude).toFixed(5)}, ${Number(longitude).toFixed(5)}`
}

export function formatDistanceKm(meters: number | string): string {
  return (Number(meters) / 1000).toLocaleString('vi-VN', { maximumFractionDigits: 1 })
}

export function formatDurationMinutes(seconds: number | string): number {
  return Math.max(1, Math.round(Number(seconds) / 60))
}
