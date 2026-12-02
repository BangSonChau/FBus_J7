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
