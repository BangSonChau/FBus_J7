import { useQuery } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'
import type { TripSearchFilters } from '../types'

export function useSearchTrips(filters: TripSearchFilters) {
  return useQuery({
    queryKey: ['trips', 'search', filters],
    queryFn: () => tripService.searchTrips(filters),
    enabled: Boolean(filters.date),
  })
}
