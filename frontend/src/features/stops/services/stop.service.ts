import { api, unwrapApiResponse } from '@/api/client'
import type { components } from '@/api/schema'

export type Stop = components['schemas']['StopResponse']
export type CreateStopInput = components['schemas']['CreateStopRequest']
export type UpdateStopInput = components['schemas']['UpdateStopRequest']
export type StopRoute = components['schemas']['StopRouteResponse']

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

  async getStopRoutes(): Promise<StopRoute[]> {
    const result = await api.GET('/api/v1/stops/routes')
    return unwrapApiResponse<StopRoute[]>(result)
  },

  /** ADMIN: gọi dịch vụ tính đường một lần rồi lưu (BR-28). Lỗi dịch vụ ngoài → 503. */
  async refreshStopRoute(stopId: string): Promise<StopRoute> {
    const result = await api.POST('/api/v1/admin/stops/{stopId}/route/refresh', {
      params: { path: { stopId } },
    })
    return unwrapApiResponse<StopRoute>(result)
  },

  async updateStop(stopId: string, body: UpdateStopInput): Promise<Stop> {
    const result = await api.PATCH('/api/v1/admin/stops/{stopId}', {
      params: { path: { stopId } },
      body,
    })
    return unwrapApiResponse<Stop>(result)
  },
}
