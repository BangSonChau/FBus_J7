import { api, unwrapApiResponse } from '@/api/client'
import type { components } from '@/api/schema'
import type {
  CreateVehicleInput,
  UpdateVehicleInput,
  Vehicle,
  VehicleQueryFilters,
  VehicleSuggestion,
} from '../types'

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

  async getVehicleSuggestions(serviceDate: string): Promise<VehicleSuggestion[]> {
    const result = await api.GET('/api/v1/admin/vehicle-suggestions', {
      params: { query: { serviceDate } },
    })
    return unwrapApiResponse<VehicleSuggestion[]>(result)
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
