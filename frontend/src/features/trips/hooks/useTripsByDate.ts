import { useQuery } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

export const TRIP_QUERY_KEYS = {
  all: ['trips'] as const,
  byDate: (date: string, includeDraft = false) => ['trips', { date, includeDraft }] as const,
}

/** `includeDraft` chỉ dành cho trang Admin; trang sinh viên/điều phối không bao giờ truyền. */
export function useTripsByDate(date: string, includeDraft = false) {
  return useQuery({
    queryKey: TRIP_QUERY_KEYS.byDate(date, includeDraft),
    queryFn: () => tripService.getTripsByDate(date, includeDraft),
    enabled: Boolean(date),
  })
}
