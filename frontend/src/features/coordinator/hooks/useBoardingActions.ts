import { useMutation, useQueryClient } from '@tanstack/react-query'
import { coordinatorService } from '../services/coordinator.service'
import type { AttendanceStatus } from '../types'

/** Sau mỗi thao tác (kể cả khi lỗi 409) tải lại roster để màn hình luôn khớp trạng thái thật trên server. */
function useRefreshRoster(tripId: string) {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ['coordinator', 'roster', tripId] }),
      queryClient.invalidateQueries({ queryKey: ['trips'] }),
    ])
}

export function useStartBoarding(tripId: string) {
  const refresh = useRefreshRoster(tripId)
  return useMutation({
    mutationFn: () => coordinatorService.startBoarding(tripId),
    onSettled: refresh,
  })
}

interface AttendanceVariables {
  bookingId: string
  status: AttendanceStatus
}

export function useSetAttendance(tripId: string) {
  const refresh = useRefreshRoster(tripId)
  return useMutation({
    mutationFn: ({ bookingId, status }: AttendanceVariables) =>
      coordinatorService.setAttendance(tripId, bookingId, status),
    onSettled: refresh,
  })
}

export function useCompleteTrip(tripId: string) {
  const refresh = useRefreshRoster(tripId)
  return useMutation({
    mutationFn: () => coordinatorService.completeTrip(tripId),
    onSettled: refresh,
  })
}
