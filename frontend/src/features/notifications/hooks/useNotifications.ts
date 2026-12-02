import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { notificationsService } from '../services/notifications.service'
import type { NotificationListResult } from '../types'

export const NOTIFICATIONS_POLL_INTERVAL_MS = 60_000

export function useMyNotifications(unreadOnly = false) {
  const { isAuthenticated } = useAuth()

  return useQuery({
    queryKey: ['notifications', 'my', unreadOnly],
    queryFn: () => notificationsService.getMyNotifications(unreadOnly),
    enabled: isAuthenticated,
    refetchInterval: NOTIFICATIONS_POLL_INTERVAL_MS,
    refetchIntervalInBackground: false,
    refetchOnWindowFocus: true,
  })
}

export function useMarkNotificationRead() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (notificationId: string) => notificationsService.markRead(notificationId),
    onMutate: async (notificationId) => {
      await queryClient.cancelQueries({ queryKey: ['notifications', 'my'] })

      queryClient.setQueriesData<NotificationListResult>(
        { queryKey: ['notifications', 'my'] },
        (previous) => {
          if (!previous) return previous
          const target = previous.items.find((item) => item.id === notificationId)
          if (!target || target.isRead) return previous
          return {
            unreadCount: Math.max(0, previous.unreadCount - 1),
            items: previous.items.map((item) =>
              item.id === notificationId ? { ...item, isRead: true } : item,
            ),
          }
        },
      )
    },
    onSettled: async () => {
      await queryClient.invalidateQueries({ queryKey: ['notifications', 'my'] })
    },
  })
}

export function useMarkAllNotificationsRead() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: () => notificationsService.markAllRead(),
    onMutate: async () => {
      await queryClient.cancelQueries({ queryKey: ['notifications', 'my'] })

      queryClient.setQueriesData<NotificationListResult>(
        { queryKey: ['notifications', 'my'] },
        (previous) => {
          if (!previous) return previous
          return {
            unreadCount: 0,
            items: previous.items.map((item) => ({ ...item, isRead: true })),
          }
        },
      )
    },
    onSettled: async () => {
      await queryClient.invalidateQueries({ queryKey: ['notifications', 'my'] })
    },
  })
}
