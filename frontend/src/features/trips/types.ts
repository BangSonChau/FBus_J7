import type { components } from '@/api/schema'

export type StopItem = components['schemas']['StopResponse']

export type TripDirection = 'TO_CAMPUS' | 'FROM_CAMPUS'
export type TripStatus = 'OPEN' | 'LOCKED' | 'BOARDING' | 'COMPLETED' | 'CANCELLED'
export type SlotKey = string
export type BookingStatus =
  'CONFIRMED' | 'WAITLISTED' | 'BOARDED' | 'NO_SHOW' | 'CANCELLED' | 'EXPIRED'

export interface SlotOption {
  value: SlotKey
  label: string
  /** Giờ bắt đầu ca (HH:mm, giờ VN) — chiều về trường tính theo mốc này. */
  start: string
  /** Giờ kết thúc ca (HH:mm, giờ VN) — chiều rời trường tính theo mốc này. */
  end: string
}

export interface DynamicSlotOption {
  value: string
  label: string
  times: string[]
}

// BR-03: 4 ca cố định của FPTU. Phải khớp backend (TripSlotSchedule).
export const SLOT_OPTIONS: SlotOption[] = [
  { value: 'SLOT_1_MORNING', label: 'Slot 1 · 07:00–09:15', start: '07:00', end: '09:15' },
  { value: 'SLOT_2_MORNING', label: 'Slot 2 · 09:30–11:45', start: '09:30', end: '11:45' },
  { value: 'SLOT_3_AFTERNOON', label: 'Slot 3 · 12:30–14:45', start: '12:30', end: '14:45' },
  { value: 'SLOT_4_EVENING', label: 'Slot 4 · 15:00–17:15', start: '15:00', end: '17:15' },
]

function shiftClock(clock: string, minutes: number): string {
  const [h, m] = clock.split(':').map(Number)
  const total = h * 60 + m + minutes
  return `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`
}

/** Khung giờ xuất phát cho phép (gồm 2 biên): TO_CAMPUS theo giờ bắt đầu ca, FROM_CAMPUS theo giờ kết thúc ca. */
export function getDepartureWindow(slot: SlotOption, direction: TripDirection) {
  return direction === 'TO_CAMPUS'
    ? { from: shiftClock(slot.start, -90), to: shiftClock(slot.start, -30) }
    : { from: shiftClock(slot.end, 15), to: shiftClock(slot.end, 60) }
}

export const SLOT_LABELS: Record<string, string> = {
  SLOT_1_MORNING: 'Slot 1 · Sáng',
  SLOT_2_MORNING: 'Slot 2 · Sáng',
  SLOT_3_AFTERNOON: 'Slot 3 · Chiều',
  SLOT_4_EVENING: 'Slot 4 · Tối',
}

export function formatSlotLabel(slotKey: string): string {
  return SLOT_LABELS[slotKey] ?? slotKey
}

export const DIRECTION_LABELS: Record<TripDirection, string> = {
  TO_CAMPUS: 'Đến ĐH FPT',
  FROM_CAMPUS: 'Rời ĐH FPT',
}

export const TRIP_STATUS_LABELS: Record<TripStatus, string> = {
  OPEN: 'Đang mở',
  LOCKED: 'Đã chốt',
  BOARDING: 'Đang đón khách',
  COMPLETED: 'Hoàn tất',
  CANCELLED: 'Đã hủy',
}

export const BOOKING_STATUS_LABELS: Record<BookingStatus, string> = {
  CONFIRMED: 'Đã có chỗ',
  WAITLISTED: 'Đang chờ',
  BOARDED: 'Đã lên xe',
  NO_SHOW: 'Vắng mặt',
  CANCELLED: 'Đã hủy',
  EXPIRED: 'Hết hạn',
}

export interface MyTripBooking {
  id: string
  status: BookingStatus
  waitlistPosition: number | null
}

export interface TripSummary {
  id: string
  tripCode: string
  serviceDate: string
  slotKey: string
  direction: TripDirection
  originStop: { id: string; code: string; name: string }
  destinationStop: { id: string; code: string; name: string }
  departureTime: string
  vehicleLabel: string | null
  capacity: number
  availableSeats: number
  waitlistCount: number
  status: TripStatus
  myBooking: MyTripBooking | null
}

export interface TripSearchFilters {
  date: string
  direction?: TripDirection
  originStopId?: string
  destinationStopId?: string
  slotKey?: SlotKey
}

export interface CreateBookingResult {
  bookingId: string
  tripId: string
  status: BookingStatus
  waitlistPosition: number | null
  createdAt: string
}

export interface CreateTripInput {
  serviceDate: string
  slotKey: SlotKey
  direction: TripDirection
  originStopId: string
  destinationStopId: string
  departureTime: string
  capacity: number
  vehicleLabel: string | null
}

export function isTripDirection(value: unknown): value is TripDirection {
  return value === 'TO_CAMPUS' || value === 'FROM_CAMPUS'
}

export function isTripStatus(value: unknown): value is TripStatus {
  return (
    value === 'OPEN' ||
    value === 'LOCKED' ||
    value === 'BOARDING' ||
    value === 'COMPLETED' ||
    value === 'CANCELLED'
  )
}

export function isBookingStatus(value: unknown): value is BookingStatus {
  return (
    value === 'CONFIRMED' ||
    value === 'WAITLISTED' ||
    value === 'BOARDED' ||
    value === 'NO_SHOW' ||
    value === 'CANCELLED' ||
    value === 'EXPIRED'
  )
}

export function formatLocalDateInput(date: Date): string {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

export function getTomorrowDateInput(): string {
  const date = new Date()
  date.setDate(date.getDate() + 1)
  return formatLocalDateInput(date)
}

export function formatTimeVN(isoDateTime: string): string {
  const date = new Date(isoDateTime)
  if (Number.isNaN(date.getTime())) return isoDateTime
  return date.toLocaleTimeString('vi-VN', {
    timeZone: 'Asia/Ho_Chi_Minh',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  })
}

/**
 * Tạo danh sách khung giờ động từ các chuyến thực tế để bộ lọc không bị cố định vào 4 slot cứng.
 * Mỗi nhóm slot hiển thị rõ giờ khởi hành (vd: "06:30 · Slot 1 · Sáng") và sắp xếp theo giờ sớm nhất.
 */
export function buildDynamicSlotOptions(trips: TripSummary[]): DynamicSlotOption[] {
  const grouped = new Map<string, Set<string>>()

  for (const trip of trips) {
    const times = grouped.get(trip.slotKey) ?? new Set<string>()
    times.add(formatTimeVN(trip.departureTime))
    grouped.set(trip.slotKey, times)
  }

  return Array.from(grouped.entries())
    .map(([value, timeSet]) => {
      const times = Array.from(timeSet).sort()
      const slotName = formatSlotLabel(value)
      return {
        value,
        times,
        label: `${times.join(', ')} · ${slotName}`,
      }
    })
    .sort((a, b) => (a.times[0] ?? '').localeCompare(b.times[0] ?? ''))
}
