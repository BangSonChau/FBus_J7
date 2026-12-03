import { api, unwrapApiResponse } from '@/api/client'
import type { components } from '@/api/schema'
import type { CreateVehicleInput, UpdateVehicleInput, Vehicle, VehicleQueryFilters } from '../types'

export const vehiclesService = {
  async getVehicles(filters: VehicleQueryFilters = {}): Promise<Vehicle[]> {
    const query = {
      StopId: filters.stopId,
      IncludeBackup: filters.includeBackup,
      OnlyActive: filters.onlyActive,
      ServiceDate: filters.serviceDate,
      SlotKey: filters.slotKey,
      Direction: filters.direction as unknown as components['schemas']['TripDirection'] | undefined,
    }
    const result = await api.GET('/api/v1/admin/vehicles', {
      params: { query },
    })
    return unwrapApiResponse<Vehicle[]>(result)
  },

  async createVehicle(body: CreateVehicleInput): Promise<Vehicle> {
    const result = await api.POST('/api/v1/admin/vehicles', { body })
    return unwrapApiResponse<Vehicle>(result)
  },

  async updateVehicle(vehicleId: string, body: UpdateVehicleInput): Promise<Vehicle> {
    const result = await api.PATCH('/api/v1/admin/vehicles/{vehicleId}', {
      params: { path: { vehicleId } },
      body,
    })
    return unwrapApiResponse<Vehicle>(result)
  },
}
