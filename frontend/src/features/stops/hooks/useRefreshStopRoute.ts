import { useMutation, useQueryClient } from '@tanstack/react-query'
import { stopService } from '../services/stop.service'
import { STOP_QUERY_KEYS } from './useStops'

export function useRefreshStopRoute() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (stopId: string) => stopService.refreshStopRoute(stopId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: STOP_QUERY_KEYS.all })
      // Giờ đến dự kiến ở danh sách chuyến phụ thuộc tuyến vừa lưu.
      void queryClient.invalidateQueries({ queryKey: ['trips'] })
    },
  })
}
