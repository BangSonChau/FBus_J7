/** Phần tối thiểu của một chuyến mà việc lọc cần (`TripSummary` thỏa mãn). Không import `types.ts` để test E2E dùng được hàm này. */
export interface JourneyTripLike {
  status: string
  availableSeats: number
  departureTime: string
}

export interface LatLng {
  latitude: number
  longitude: number
}

/** Số trạm gần nhà được gợi ý. */
export const JOURNEY_STOP_COUNT = 2
/** Trạm gần nhất xa hơn mức này thì nhắc sinh viên điểm nhà khá xa các trạm. */
export const FAR_FROM_STOPS_KM = 25

const EARTH_RADIUS_KM = 6371
const LOCK_BEFORE_DEPARTURE_MS = 12 * 60 * 60 * 1000

const toRadians = (degrees: number) => (degrees * Math.PI) / 180

/** Khoảng cách đường chim bay (km). */
export function haversineKm(a: LatLng, b: LatLng): number {
  const dLat = toRadians(b.latitude - a.latitude)
  const dLng = toRadians(b.longitude - a.longitude)
  const h =
    Math.sin(dLat / 2) ** 2 +
    Math.cos(toRadians(a.latitude)) * Math.cos(toRadians(b.latitude)) * Math.sin(dLng / 2) ** 2
  return 2 * EARTH_RADIUS_KM * Math.asin(Math.min(1, Math.sqrt(h)))
}

export function nearestStops<T extends LatLng>(
  home: LatLng,
  stops: readonly T[],
  count: number = JOURNEY_STOP_COUNT,
): Array<{ stop: T; distanceKm: number }> {
  return stops
    .map((stop) => ({ stop, distanceKm: haversineKm(home, stop) }))
    .sort((a, b) => a.distanceKm - b.distanceKm)
    .slice(0, count)
}

export function isFarFromStops(distanceKm: number): boolean {
  return distanceKm > FAR_FROM_STOPS_KM
}

/** Ghép ngày `YYYY-MM-DD` và giờ `HH:mm` theo giờ Việt Nam (UTC+7), không phụ thuộc múi giờ trình duyệt. */
export function toVnDate(date: string, time: string): Date {
  return new Date(`${date}T${time}:00+07:00`)
}

/**
 * Chuyến sớm nhất mà sinh viên còn đặt được: OPEN, còn ghế, chưa tới mốc khóa `T - 12 giờ`
 * và khởi hành từ `notBefore` trở đi. Máy chủ vẫn là nơi quyết định cuối khi đặt chỗ.
 */
export function pickJourneyTrip<T extends JourneyTripLike>(
  trips: readonly T[],
  now: Date,
  notBefore: Date,
): T | null {
  let best: T | null = null
  let bestTime = Infinity
  for (const trip of trips) {
    const departure = new Date(trip.departureTime).getTime()
    if (
      trip.status !== 'OPEN' ||
      trip.availableSeats <= 0 ||
      !(departure - LOCK_BEFORE_DEPARTURE_MS > now.getTime()) ||
      departure < notBefore.getTime()
    ) {
      continue
    }
    if (departure < bestTime) {
      best = trip
      bestTime = departure
    }
  }
  return best
}

const coord = (value: number) => Number(value.toFixed(6))

/** Khung nhúng Google Maps (chế độ công cộng), không cần khóa API. Định dạng không chính thức, có thể bị Google đổi. */
export function buildTransitEmbedUrl(origin: LatLng, destination: LatLng): string {
  return (
    'https://www.google.com/maps/embed?origin=mfe&pb=!1m10!4m9!3e3' +
    `!4m3!3m2!1d${coord(origin.latitude)}!2d${coord(origin.longitude)}` +
    `!4m3!3m2!1d${coord(destination.latitude)}!2d${coord(destination.longitude)}`
  )
}

/** Đường dẫn mở Google Maps ở tab mới (Maps URLs chính thức, không cần khóa). */
export function buildTransitLink(origin: LatLng, destination: LatLng): string {
  return (
    'https://www.google.com/maps/dir/?api=1' +
    `&origin=${coord(origin.latitude)},${coord(origin.longitude)}` +
    `&destination=${coord(destination.latitude)},${coord(destination.longitude)}` +
    '&travelmode=transit'
  )
}
