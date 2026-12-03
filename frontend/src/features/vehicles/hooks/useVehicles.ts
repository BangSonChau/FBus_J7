import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { vehiclesService } from '../services/vehicles.service'
import type { CreateVehicleInput, UpdateVehicleInput, VehicleQueryFilters } from '../types'

export function useVehicles(filters: VehicleQueryFilters = {}, enabled = true) {
  return useQuery({
    queryKey: ['admin', 'vehicles', filters],
    queryFn: () => vehiclesService.getVehicles(filters),
    enabled,
  })
}

export function useCreateVehicle() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (body: CreateVehicleInput) => vehiclesService.createVehicle(body),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'vehicles'] })
    },
  })
}

export function useUpdateVehicle() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ vehicleId, body }: { vehicleId: string; body: UpdateVehicleInput }) =>
      vehiclesService.updateVehicle(vehicleId, body),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['admin', 'vehicles'] }),
        queryClient.invalidateQueries({ queryKey: ['trips'] }),
      ])
    },
  })
}
