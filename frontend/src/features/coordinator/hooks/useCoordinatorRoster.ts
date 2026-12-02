import { useQuery } from '@tanstack/react-query'
import { coordinatorService } from '../services/coordinator.service'

export function useCoordinatorRoster(tripId: string | undefined) {
  return useQuery({
    queryKey: ['coordinator', 'roster', tripId],
    queryFn: () => coordinatorService.getTripRoster(tripId!),
    enabled: Boolean(tripId),
  })
}
