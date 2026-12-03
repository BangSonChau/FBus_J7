import { useQuery } from '@tanstack/react-query'
import { vehiclesService } from '../services/vehicles.service'

export const VEHICLE_SUGGESTIONS_QUERY_KEY = ['admin', 'vehicle-suggestions'] as const

export function useVehicleSuggestions(serviceDate: string) {
  return useQuery({
    queryKey: [...VEHICLE_SUGGESTIONS_QUERY_KEY, serviceDate],
    queryFn: () => vehiclesService.getVehicleSuggestions(serviceDate),
    enabled: Boolean(serviceDate),
  })
}
