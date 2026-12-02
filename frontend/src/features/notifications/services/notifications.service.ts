import { api, unwrapApiResponse } from '@/api/client'
import type { NotificationItem, NotificationListResult, ReadAllResult } from '../types'

export const notificationsService = {
  async getMyNotifications(unreadOnly = false): Promise<NotificationListResult> {
    const result = await api.GET('/api/v1/notifications/my', {
      params: { query: { unreadOnly } },
    })
    return unwrapApiResponse<NotificationListResult>(result)
  },

  async markRead(notificationId: string): Promise<NotificationItem> {
    const result = await api.PATCH('/api/v1/notifications/{notificationId}/read', {
      params: { path: { notificationId } },
    })
    return unwrapApiResponse<NotificationItem>(result)
  },

  async markAllRead(): Promise<ReadAllResult> {
    const result = await api.POST('/api/v1/notifications/read-all')
    return unwrapApiResponse<ReadAllResult>(result)
  },
}
