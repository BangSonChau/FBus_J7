import { useQuery } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

export const TRIP_QUERY_KEYS = {
  all: ['trips'] as const,
  byDate: (date: string) => ['trips', { date }] as const,
}

export function useTripsByDate(date: string) {
  return useQuery({
    queryKey: TRIP_QUERY_KEYS.byDate(date),
    queryFn: () => tripService.getTripsByDate(date),
    enabled: Boolean(date),
  })
}
