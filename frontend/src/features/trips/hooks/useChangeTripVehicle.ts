import { useMutation, useQueryClient } from '@tanstack/react-query'
import { tripService } from '../services/trip.service'

export interface ChangeTripVehicleVariables {
  tripId: string
  vehicleId: string
  reason: string
}

export function useChangeTripVehicle() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ tripId, vehicleId, reason }: ChangeTripVehicleVariables) =>
      tripService.changeTripVehicle(tripId, vehicleId, reason),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
        queryClient.invalidateQueries({ queryKey: ['bookings', 'my'] }),
        queryClient.invalidateQueries({ queryKey: ['admin', 'vehicles'] }),
      ])
    },
  })
}
