export type StatusGroup = 'ACTIVE' | 'HISTORY'

export type BookingStatus =
  'CONFIRMED' | 'WAITLISTED' | 'BOARDED' | 'NO_SHOW' | 'CANCELLED' | 'EXPIRED'

export interface BookingStop {
  id: string
  code: string
  name: string
}

// shortcut: viết tay theo `docs/05-API-SPEC.md` §4.2 (trip giống §3.2), xóa khi #10 merge và đã chạy `npm run gen:api`.
export interface MyBooking {
  bookingId: string
  status: BookingStatus
  /** Chỉ có giá trị khi `WAITLISTED`. */
  waitlistPosition: number | null
  canCancel: boolean
  createdAt: string
  trip: {
    id: string
    tripCode: string
    serviceDate: string
    slotKey: string
    direction: 'TO_CAMPUS' | 'FROM_CAMPUS'
    originStop: BookingStop
    destinationStop: BookingStop
    departureTime: string
  }
}
