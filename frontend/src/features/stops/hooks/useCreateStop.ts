import { useMutation, useQueryClient } from '@tanstack/react-query'
import { stopService, type CreateStopInput } from '../services/stop.service'
import { STOP_QUERY_KEYS } from './useStops'

export function useCreateStop() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (body: CreateStopInput) => stopService.createStop(body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: STOP_QUERY_KEYS.all })
    },
  })
}
