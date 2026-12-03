import { useMutation, useQueryClient } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

export interface RescheduleOrUpdateTripVariables {
  tripId: string
  departureTime?: string
  capacity?: number
  reason?: string
}

export function useRescheduleTrip() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ tripId, departureTime, capacity, reason }: RescheduleOrUpdateTripVariables) =>
      tripService.rescheduleTrip(tripId, { departureTime, capacity, reason }),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
        queryClient.invalidateQueries({ queryKey: ['bookings', 'my'] }),
      ])
    },
  })
}

export const useRescheduleOrUpdateTrip = useRescheduleTrip
