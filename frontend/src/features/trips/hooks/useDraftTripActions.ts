import { useMutation, useQueryClient } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'
import type { CreateTripInput } from '../types'
import { TRIP_QUERY_KEYS } from './useTripsByDate'

function useInvalidateTrips() {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: TRIP_QUERY_KEYS.all })
}

export function useUpdateDraftTrip() {
  const invalidate = useInvalidateTrips()
  return useMutation({
    mutationFn: ({ tripId, input }: { tripId: string; input: CreateTripInput }) =>
      tripService.updateDraftTrip(tripId, input),
    onSuccess: invalidate,
  })
}

export function useDeleteDraftTrip() {
  const invalidate = useInvalidateTrips()
  return useMutation({
    mutationFn: (tripId: string) => tripService.deleteDraftTrip(tripId),
    onSuccess: invalidate,
  })
}

export function usePublishTrip() {
  const invalidate = useInvalidateTrips()
  return useMutation({
    mutationFn: (tripId: string) => tripService.publishTrip(tripId),
    onSuccess: invalidate,
  })
}

export function usePublishDayTrips() {
  const invalidate = useInvalidateTrips()
  return useMutation({
    mutationFn: (serviceDate: string) => tripService.publishDay(serviceDate),
    onSuccess: invalidate,
  })
}
