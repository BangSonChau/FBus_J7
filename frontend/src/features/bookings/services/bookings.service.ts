import { api, unwrapApiResponse } from '@/api/client'
import type { CancelBookingResult, MyBooking, StatusGroup, SwitchTripResult } from '../types'

export const bookingsService = {
  async getMyBookings(statusGroup: StatusGroup): Promise<MyBooking[]> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const result = await api.GET('/api/v1/bookings/my', {
      params: { query: { statusGroup: statusGroup as unknown as number } },
    })
    return unwrapApiResponse<MyBooking[]>(result)
  },

  async cancelBooking(bookingId: string): Promise<CancelBookingResult> {
    const result = await api.POST('/api/v1/bookings/{bookingId}/cancel', {
      params: { path: { bookingId } },
    })
    return unwrapApiResponse<CancelBookingResult>(result)
  },

  async switchTrip(bookingId: string, targetTripId: string): Promise<SwitchTripResult> {
    const result = await api.POST('/api/v1/bookings/{bookingId}/switch-trip', {
      params: { path: { bookingId } },
      body: { targetTripId },
    })
    return unwrapApiResponse<SwitchTripResult>(result)
  },
}
