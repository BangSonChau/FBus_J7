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
  comparison?: SuggestionComparison | null
}

// shortcut: khai tay theo 05-API-SPEC §6.5 (BR-30) vì #171 chưa merge; khi #171 merge thì thay bằng
// components['schemas']['SuggestionComparisonDto'] sau `npm run gen:api`.
// Tiền là int64 nên schema sinh ra có thể là `number | string`.
type Money = number | string | null
export interface SuggestionSnapshot {
  vehicle: components['schemas']['SuggestedVehicleDto'] | null
  confirmedCount: number
  waitlistedCount: number
  servedCount: number
  unservedCount: number
  fuelCostVnd: Money
  estimatedArrivalTime: string
}
export interface SuggestionComparison {
  before: SuggestionSnapshot
  after: SuggestionSnapshot | null
  delta: { servedCount: number; fuelCostVnd: Money; etaMinutes: number } | null
  etaWarning?: string | null
}

export interface VehicleQueryFilters {
  stopId?: string
  includeBackup?: boolean
  onlyActive?: boolean
  serviceDate?: string
  slotKey?: string
  direction?: TripDirection
}
