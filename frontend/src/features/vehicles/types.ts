import type { components } from '@/api/schema'
import type { TripDirection } from '@/features/trips/types'

export type Vehicle = components['schemas']['VehicleResponse']
export type VehicleStop = components['schemas']['VehicleStopDto']
export type CreateVehicleInput = components['schemas']['CreateVehicleRequest']
export type UpdateVehicleInput = components['schemas']['UpdateVehicleRequest']

export type VehicleSuggestionKind = 'WAITLIST_RESCUE' | 'FUEL_SAVING' | 'NO_SOLUTION'
/** Schema sinh ra ghi `kind` là number; máy chủ thực tế trả chuỗi (JsonStringEnumConverter). */
export type VehicleSuggestion = Omit<components['schemas']['VehicleSuggestionResponse'], 'kind'> & {
  kind: VehicleSuggestionKind
}

export type SuggestionComparison = components['schemas']['SuggestionComparisonDto']
export type SuggestionSnapshot = components['schemas']['SuggestionSnapshotDto']

export interface VehicleQueryFilters {
  stopId?: string
  includeBackup?: boolean
  onlyActive?: boolean
  serviceDate?: string
  slotKey?: string
  direction?: TripDirection
}
