import { api, unwrapApiResponse } from '@/api/client'
import type { MyBooking, StatusGroup } from '../types'

export const bookingsService = {
  async getMyBookings(statusGroup: StatusGroup): Promise<MyBooking[]> {
    const result = await api.GET('/api/v1/bookings/my', {
      params: { query: { statusGroup } },
    })
    return unwrapApiResponse<MyBooking[]>(result)
  },
}
