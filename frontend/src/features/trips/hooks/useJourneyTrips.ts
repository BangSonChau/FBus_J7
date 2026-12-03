import { useQueries, type UseQueryResult } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'
import type { TripDirection, TripSearchFilters, TripSummary } from '../types'

interface JourneyTripsArgs {
  date: string
  direction: TripDirection
  stopIds: string[]
}

/** Tìm chuyến cho từng trạm gợi ý; kết quả cùng thứ tự với `stopIds`. Khóa query dùng chung cache với `useSearchTrips`. */
export function useJourneyTrips({
  date,
  direction,
  stopIds,
}: JourneyTripsArgs): UseQueryResult<TripSummary[]>[] {
  return useQueries({
    queries: stopIds.map((stopId) => {
      const filters: TripSearchFilters =
        direction === 'FROM_CAMPUS'
          ? { date, direction, destinationStopId: stopId }
          : { date, direction, originStopId: stopId }
      return {
        queryKey: ['trips', 'search', filters],
        queryFn: () => tripService.searchTrips(filters),
        enabled: Boolean(date),
      }
    }),
  })
}
