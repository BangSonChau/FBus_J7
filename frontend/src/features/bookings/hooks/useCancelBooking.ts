import { useMutation, useQueryClient } from '@tanstack/react-query'
import { bookingsService } from '../services/bookings.service'

export function useCancelBooking() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (bookingId: string) => bookingsService.cancelBooking(bookingId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['bookings', 'my'] }),
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
      ])
    },
  })
}
