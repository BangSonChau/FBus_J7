import { useMutation, useQueryClient } from '@tanstack/react-query'
import { stopService, type UpdateStopInput } from '../services/stop.service'
import { STOP_QUERY_KEYS } from './useStops'

interface UpdateStopVariables {
  stopId: string
  body: UpdateStopInput
}

export function useUpdateStop() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ stopId, body }: UpdateStopVariables) => stopService.updateStop(stopId, body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: STOP_QUERY_KEYS.all })
    },
  })
}
