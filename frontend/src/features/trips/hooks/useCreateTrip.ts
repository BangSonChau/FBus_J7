import { useMutation, useQueryClient } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'
import type { CreateTripInput } from '../types'
import { TRIP_QUERY_KEYS } from './useTripsByDate'

export function useCreateTrip() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (input: CreateTripInput) => tripService.createTrip(input),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: TRIP_QUERY_KEYS.all })
    },
  })
}
