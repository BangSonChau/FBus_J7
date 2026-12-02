import type { components } from '@/api/schema'
import type { BookingStatus, TripStatus } from '@/features/trips/types'

export type RosterTrip = Omit<components['schemas']['RosterTripDto'], 'status'> & {
  status: TripStatus
}

export type RosterTicket = Omit<components['schemas']['RosterTicketDto'], 'status'> & {
  status: BookingStatus
}

export type RosterWaitlistItem = Omit<components['schemas']['RosterWaitlistDto'], 'status'> & {
  status: BookingStatus
}

export interface CoordinatorRoster {
  trip: RosterTrip
  confirmedList: RosterTicket[]
  waitlist: RosterWaitlistItem[]
}

export type AttendanceStatus = Extract<BookingStatus, 'BOARDED' | 'NO_SHOW' | 'CONFIRMED'>

export interface AttendanceResult {
  bookingId: string
  status: BookingStatus
  boardedAt: string | null
  checkedBy: string | null
  boardedCount: number
  confirmedCount: number
  noShowCount: number
  capacity: number
}

export interface CompleteTripResult {
  tripId: string
  status: TripStatus
  boardedCount: number
  noShowCount: number
  capacity: number
}
