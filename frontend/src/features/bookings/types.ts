import type { components } from '@/api/schema'

export type MyBooking = components['schemas']['MyBookingResponse']
export type BookingStatus = components['schemas']['BookingStatus']
export type StatusGroup = NonNullable<components['schemas']['BookingStatusGroup']>
