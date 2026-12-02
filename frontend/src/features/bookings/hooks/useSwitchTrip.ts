import { useMutation, useQueryClient } from '@tanstack/react-query'
import { bookingsService } from '../services/bookings.service'

interface SwitchTripVariables {
  bookingId: string
  targetTripId: string
}

export function useSwitchTrip() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ bookingId, targetTripId }: SwitchTripVariables) =>
      bookingsService.switchTrip(bookingId, targetTripId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['bookings', 'my'] }),
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
      ])
    },
  })
}
