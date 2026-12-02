import { useMutation, useQueryClient } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

interface RescheduleTripVariables {
  tripId: string
  departureTime: string
  reason: string
}

export function useRescheduleTrip() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ tripId, departureTime, reason }: RescheduleTripVariables) =>
      tripService.rescheduleTrip(tripId, departureTime, reason),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
        queryClient.invalidateQueries({ queryKey: ['bookings', 'my'] }),
      ])
    },
  })
}
