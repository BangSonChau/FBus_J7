import { useMutation, useQueryClient } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

interface CancelTripVariables {
  tripId: string
  reason: string
}

export function useCancelTrip() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ tripId, reason }: CancelTripVariables) => tripService.cancelTrip(tripId, reason),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
        queryClient.invalidateQueries({ queryKey: ['bookings', 'my'] }),
      ])
    },
  })
}
