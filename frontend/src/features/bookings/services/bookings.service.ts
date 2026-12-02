import { api, unwrapApiResponse } from '@/api/client'
import type { MyBooking, StatusGroup } from '../types'

export const bookingsService = {
  async getMyBookings(statusGroup: StatusGroup): Promise<MyBooking[]> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const result = await api.GET('/api/v1/bookings/my', {
      params: { query: { statusGroup: statusGroup as unknown as number } },
    })
    return unwrapApiResponse<MyBooking[]>(result)
  },
}
