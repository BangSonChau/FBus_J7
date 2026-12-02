import { api, unwrapApiResponse } from '@/api/client'
import type { components } from '@/api/schema'

export type Stop = components['schemas']['StopResponse']
export type CreateStopInput = components['schemas']['CreateStopRequest']
export type UpdateStopInput = components['schemas']['UpdateStopRequest']

export const stopService = {
  async getStops(includeInactive = false): Promise<Stop[]> {
    const result = await api.GET('/api/v1/stops', {
      params: { query: { includeInactive } },
    })
    return unwrapApiResponse<Stop[]>(result)
  },

  async createStop(body: CreateStopInput): Promise<Stop> {
    const result = await api.POST('/api/v1/admin/stops', { body })
    return unwrapApiResponse<Stop>(result)
  },

  async updateStop(stopId: string, body: UpdateStopInput): Promise<Stop> {
    const result = await api.PATCH('/api/v1/admin/stops/{stopId}', {
      params: { path: { stopId } },
      body,
    })
    return unwrapApiResponse<Stop>(result)
  },
}
