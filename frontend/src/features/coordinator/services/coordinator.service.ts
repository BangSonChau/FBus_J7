import { api, unwrapApiResponse } from '@/api/client'
import type { CoordinatorRoster } from '../types'

export const coordinatorService = {
  async getTripRoster(tripId: string): Promise<CoordinatorRoster> {
    const result = await api.GET('/api/v1/coordinator/trips/{tripId}/roster', {
      params: { path: { tripId } },
    })
    const data = unwrapApiResponse<CoordinatorRoster>(result)
    return {
      ...data,
      waitlist: [...data.waitlist].sort((a, b) => a.queueSeq - b.queueSeq),
    }
  },
}
