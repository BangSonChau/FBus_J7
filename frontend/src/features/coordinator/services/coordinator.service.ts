import { api, unwrapApiResponse } from '@/api/client'
import type {
  AttendanceResult,
  AttendanceStatus,
  CompleteTripResult,
  CoordinatorRoster,
  RosterTrip,
} from '../types'

export const coordinatorService = {
  async getTripRoster(tripId: string): Promise<CoordinatorRoster> {
    const result = await api.GET('/api/v1/coordinator/trips/{tripId}/roster', {
      params: { path: { tripId } },
    })
    const data = unwrapApiResponse<CoordinatorRoster>(result)
    return {
      ...data,
      waitlist: [...data.waitlist].sort((a, b) => Number(a.queueSeq) - Number(b.queueSeq)),
    }
  },
  async startBoarding(tripId: string): Promise<RosterTrip> {
    const result = await api.POST('/api/v1/coordinator/trips/{tripId}/start-boarding', {
      params: { path: { tripId } },
    })
    return unwrapApiResponse<RosterTrip>(result)
  },

  async setAttendance(
    tripId: string,
    bookingId: string,
    status: AttendanceStatus,
  ): Promise<AttendanceResult> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const result = await api.PATCH(
      '/api/v1/coordinator/trips/{tripId}/bookings/{bookingId}/attendance',
      {
        params: { path: { tripId, bookingId } },
        body: { status: status as unknown as number },
      },
    )
    return unwrapApiResponse<AttendanceResult>(result)
  },

  async completeTrip(tripId: string): Promise<CompleteTripResult> {
    const result = await api.POST('/api/v1/coordinator/trips/{tripId}/complete', {
      params: { path: { tripId } },
    })
    return unwrapApiResponse<CompleteTripResult>(result)
  },
}
