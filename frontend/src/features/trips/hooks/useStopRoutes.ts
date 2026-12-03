import { useQuery } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

export function useStopRoutes(enabled = true) {
  return useQuery({
    queryKey: ['stops', 'routes'],
    queryFn: () => tripService.getStopRoutes(),
    enabled,
    staleTime: 5 * 60 * 1000,
  })
}
