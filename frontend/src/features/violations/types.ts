import type { components } from '@/api/schema'

export type StudentSearchItem = components['schemas']['StudentSearchItemDto']
export type StudentViolations = components['schemas']['StudentViolationsResponse']
export type ViolationItem = components['schemas']['NoShowViolationItemDto']
export type UnbanResult = components['schemas']['UnbanStudentResponse']

export const MIN_SEARCH_LENGTH = 2
export const MAX_UNBAN_REASON_LENGTH = 500

const dateTimeFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh',
  hour: '2-digit',
  minute: '2-digit',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
})

export function formatDateTimeVN(iso: string): string {
  return dateTimeFormat.format(new Date(iso))
}

/** Đang bị khóa đặt chỗ khi mốc hết hạn nằm ở tương lai (BR-22). */
export function isBanned(bookingBannedUntil: string | null): boolean {
  return bookingBannedUntil !== null && new Date(bookingBannedUntil).getTime() > Date.now()
}
