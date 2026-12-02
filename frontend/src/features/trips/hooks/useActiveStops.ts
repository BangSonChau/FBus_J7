import { useQuery } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

export function useActiveStops() {
  return useQuery({
    queryKey: ['stops', { includeInactive: false }] as const,
    queryFn: () => tripService.getActiveStops(),
  })
}
