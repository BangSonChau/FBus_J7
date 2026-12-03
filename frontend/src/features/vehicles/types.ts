import type { components } from '@/api/schema'
import type { TripDirection } from '@/features/trips/types'

export type Vehicle = components['schemas']['VehicleResponse']
export type VehicleStop = components['schemas']['VehicleStopDto']
export type CreateVehicleInput = components['schemas']['CreateVehicleRequest']
export type UpdateVehicleInput = components['schemas']['UpdateVehicleRequest']

export interface VehicleQueryFilters {
  stopId?: string
  includeBackup?: boolean
  onlyActive?: boolean
  serviceDate?: string
  slotKey?: string
  direction?: TripDirection
}
