import { useMutation, useQueryClient } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

export interface BookTripVariables {
  tripId: string
  joinWaitlistIfFull: boolean
}

export function useBookTrip() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ tripId, joinWaitlistIfFull }: BookTripVariables) =>
      tripService.bookTrip(tripId, joinWaitlistIfFull),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
        queryClient.invalidateQueries({ queryKey: ['bookings', 'my'] }),
      ])
    },
    onError: async () => {
      await queryClient.invalidateQueries({ queryKey: ['trips'] })
    },
  })
}
