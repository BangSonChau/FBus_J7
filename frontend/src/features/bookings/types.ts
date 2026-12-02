import type { components } from '@/api/schema'

export type BookingStatus =
  'CONFIRMED' | 'WAITLISTED' | 'BOARDED' | 'NO_SHOW' | 'CANCELLED' | 'EXPIRED'

export type StatusGroup = 'ACTIVE' | 'HISTORY'

export type MyBooking = Omit<components['schemas']['MyBookingResponse'], 'status'> & {
  status: BookingStatus
}

export type CancelBookingResult = Omit<components['schemas']['CancelBookingResponse'], 'status'> & {
  status: BookingStatus
}

export type SwitchTripResult = Omit<components['schemas']['SwitchTripResponse'], 'newBooking'> & {
  newBooking: Omit<components['schemas']['SwitchTripNewBookingDto'], 'status'> & {
    status: BookingStatus
  }
}
