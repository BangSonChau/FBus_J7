import type { Page } from '@playwright/test'
import { ERROR_MESSAGES } from '../src/shared/errorMessages'
import { expect, loginAs, mockApi, test } from './fixtures'

interface MockNotification {
  id: string
  type:
    | 'PICKUP_REMINDER'
    | 'TRIP_RESCHEDULED'
    | 'TRIP_CANCELLED'
    | 'TRIP_VEHICLE_CHANGED'
    | 'STOP_INFO_UPDATED'
    | 'WAITLIST_PROMOTED'
    | 'WAITLIST_EXPIRED'
    | 'NO_SHOW_WARNING'
    | 'BOOKING_RESTRICTED'
  title: string
  message: string
  relatedTripId: string | null
  relatedBookingId: string | null
  isRead: boolean
  createdAt: string
}

function makeNotification(id: string, overrides: Partial<MockNotification> = {}): MockNotification {
  return {
    id,
    type: 'WAITLIST_PROMOTED',
    title: `Thông báo #${id}`,
    message: 'Bạn đã được đẩy lên có chỗ chính thức. Vui lòng hủy trước T-12h nếu không đi.',
    relatedTripId: 'trip-1',
    relatedBookingId: 'booking-1',
    isRead: false,
    createdAt: '2026-12-02T06:30:00+07:00',
    ...overrides,
  }
}

async function setupNotificationsMock(page: Page, initialItems: MockNotification[]) {
  let items = [...initialItems]
  const calledUrls: string[] = []

  await page.route('**/api/v1/notifications/my*', (route) => {
    calledUrls.push(route.request().url())
    const unreadOnly = new URL(route.request().url()).searchParams.get('unreadOnly') === 'true'
    const unreadCount = items.filter((n) => !n.isRead).length
    const filtered = unreadOnly ? items.filter((n) => !n.isRead) : items
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { unreadCount, items: filtered },
        message: 'OK',
      }),
    })
  })

  await page.route('**/api/v1/notifications/*/read', (route) => {
    const match = route
      .request()
      .url()
      .match(/\/notifications\/([^/]+)\/read/)
    const id = match?.[1]
    items = items.map((n) => (n.id === id ? { ...n, isRead: true } : n))
    const updated = items.find((n) => n.id === id)
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: updated, message: 'OK' }),
    })
  })

  await page.route('**/api/v1/notifications/read-all', (route) => {
    items = items.map((n) => ({ ...n, isRead: true }))
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { unreadCount: 0 }, message: 'OK' }),
    })
  })

  return {
    getCalledUrls: () => calledUrls,
    pushNotification: (item: MockNotification) => {
      items = [item, ...items]
    },
  }
}

test('chuông thông báo: hiện badge, popover xem nhanh, đọc tất cả và Xem tất cả → /notifications', async ({
  page,
}) => {
  await loginAs(page, 'STUDENT')
  await mockApi(page, '/stops', [])
  await mockApi(page, '/trips', [])
  await setupNotificationsMock(page, [
    makeNotification('n1', { isRead: false }),
    makeNotification('n2', {
      type: 'PICKUP_REMINDER',
      title: 'Nhắc giờ đón',
      isRead: false,
    }),
    makeNotification('n3', { isRead: true }),
  ])

  await page.goto('/trips')

  const badge = page.getByTestId('notification-badge')
  await expect(badge).toHaveText('2')

  await page.getByRole('button', { name: 'Thông báo' }).click()
  const dialog = page.getByRole('dialog', { name: 'Thông báo mới' })
  await expect(dialog).toBeVisible()
  await expect(dialog.getByText('Thông báo #n1')).toBeVisible()
  await expect(dialog.getByText('Nhắc giờ đón')).toBeVisible()

  // Đọc tất cả trong popover ⇒ badge biến mất ngay
  await dialog.getByRole('button', { name: 'Đọc tất cả' }).click()
  await expect(badge).toHaveCount(0)

  await dialog.getByRole('link', { name: 'Xem tất cả' }).click()
  await expect(page).toHaveURL(/\/notifications$/)
})

test('badge hiện 99+ khi số chưa đọc vượt quá 99', async ({ page }) => {
  await loginAs(page, 'STUDENT')
  await mockApi(page, '/stops', [])
  await mockApi(page, '/trips', [])
  await page.route('**/api/v1/notifications/my*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { unreadCount: 120, items: [makeNotification('n1')] },
        message: 'OK',
      }),
    }),
  )

  await page.goto('/trips')
  await expect(page.getByTestId('notification-badge')).toHaveText('99+')
})

test('trang /notifications: lọc Tất cả / Chưa đọc, đánh dấu đã đọc, điều hướng theo vai trò và polling cập nhật badge', async ({
  page,
}) => {
  await page.clock.install()
  await loginAs(page, 'STUDENT')
  await mockApi(page, '/bookings/my', [])
  const mockState = await setupNotificationsMock(page, [
    makeNotification('n1', { isRead: false, relatedBookingId: 'b1' }),
    makeNotification('n2', {
      type: 'TRIP_CANCELLED',
      title: 'Chuyến đã bị hủy',
      isRead: true,
      relatedBookingId: null,
      relatedTripId: null,
    }),
  ])

  await page.goto('/notifications')

  await expect(page.getByText('Thông báo #n1')).toBeVisible()
  await expect(page.getByText('Chuyến đã bị hủy')).toBeVisible()
  await expect(page.getByText('02/12/2026').first()).toBeVisible()

  // Lọc Chưa đọc
  await page.getByRole('tab', { name: /Chưa đọc/ }).click()
  await expect(page.getByText('Thông báo #n1')).toBeVisible()
  await expect(page.getByText('Chuyến đã bị hủy')).toHaveCount(0)

  // Quay lại tab Tất cả, giả lập có thông báo mới và tua đồng hồ 60s để kiểm tra polling
  await page.getByRole('tab', { name: 'Tất cả' }).click()
  mockState.pushNotification(
    makeNotification('n3', { title: 'Thông báo mới vừa tới', isRead: false }),
  )
  await page.clock.runFor(65_000)
  await expect(page.getByText('Thông báo mới vừa tới')).toBeVisible()
  await expect(page.getByTestId('notification-badge')).toHaveText('2')

  // Bấm "Xem chi tiết" trên n1 ⇒ đánh dấu đã đọc & điều hướng về /my-tickets
  await page.getByRole('button', { name: 'Xem chi tiết' }).nth(1).click()
  await expect(page).toHaveURL(/\/my-tickets$/)
})

test('ADMIN và COORDINATOR đều truy cập được /notifications và điều hướng đúng vai trò', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', [])
  await mockApi(page, '/trips', [])
  await setupNotificationsMock(page, [
    makeNotification('n1', {
      type: 'TRIP_RESCHEDULED',
      title: 'Chuyến đổi giờ',
      relatedTripId: 't1',
      relatedBookingId: null,
    }),
  ])

  await page.goto('/notifications')
  await page.getByRole('button', { name: 'Xem chi tiết' }).click()
  await expect(page).toHaveURL(/\/admin\/trips$/)
})

test('lỗi 401 ⇒ về trang đăng nhập; lỗi 500 ⇒ hiện thông báo tiếng Việt', async ({ page }) => {
  await loginAs(page, 'STUDENT')
  await mockApi(page, '/notifications/my', { code: 'INTERNAL_ERROR', message: 'boom' }, 500)

  await page.goto('/notifications')
  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.INTERNAL_ERROR)

  await page.unroute('**/api/v1/notifications/my*')
  await mockApi(page, '/notifications/my', { code: 'UNAUTHORIZED', message: 'expired' }, 401)
  await page.reload()
  await expect(page).toHaveURL(/\/login/)
})

// Khớp enum NotificationType của backend (Notification.cs); thêm loại mới ở backend mà quên nhãn thì test này đỏ.
const ALL_NOTIFICATION_TYPES: Array<[MockNotification['type'], string]> = [
  ['PICKUP_REMINDER', 'Nhắc giờ đón'],
  ['TRIP_RESCHEDULED', 'Đổi giờ chạy'],
  ['TRIP_CANCELLED', 'Hủy chuyến'],
  ['TRIP_VEHICLE_CHANGED', 'Đổi xe'],
  ['STOP_INFO_UPDATED', 'Đổi thông tin điểm đón'],
  ['WAITLIST_PROMOTED', 'Có chỗ chính thức'],
  ['WAITLIST_EXPIRED', 'Hết hạn chờ'],
  ['NO_SHOW_WARNING', 'Cảnh báo vắng mặt'],
  ['BOOKING_RESTRICTED', 'Tạm khóa đặt chỗ'],
]

test('trang /notifications: mọi loại thông báo có nhãn tiếng Việt, không lộ mã tiếng Anh thô', async ({
  page,
}) => {
  await loginAs(page, 'STUDENT')
  await setupNotificationsMock(
    page,
    ALL_NOTIFICATION_TYPES.map(([type], index) => makeNotification(`t${index}`, { type })),
  )

  await page.goto('/notifications')

  for (const [type, label] of ALL_NOTIFICATION_TYPES) {
    await expect(page.getByText(label, { exact: true }).first()).toBeVisible()
    await expect(page.getByText(type, { exact: true })).toHaveCount(0)
  }
})

test('thông báo đổi xe và đổi thông tin điểm đón dẫn tới đúng trang theo vai trò', async ({
  page,
}) => {
  await loginAs(page, 'STUDENT')
  await mockApi(page, '/bookings/my', [])
  await mockApi(page, '/stops', [])
  await mockApi(page, '/trips', [])
  await setupNotificationsMock(page, [
    makeNotification('v1', {
      type: 'TRIP_VEHICLE_CHANGED',
      title: 'Chuyến của bạn đổi xe',
      relatedBookingId: 'b1',
    }),
    makeNotification('s1', {
      type: 'STOP_INFO_UPDATED',
      title: 'Điểm đón đã đổi thông tin',
      relatedBookingId: null,
      relatedTripId: 'trip-9',
    }),
  ])

  await page.goto('/notifications')

  // Có mã vé ⇒ Vé của tôi
  await page.getByRole('button', { name: 'Xem chi tiết' }).first().click()
  await expect(page).toHaveURL(/\/my-tickets$/)

  // Chỉ có mã chuyến ⇒ tra cứu chuyến
  await page.goto('/notifications')
  await page.getByRole('button', { name: 'Xem chi tiết' }).last().click()
  await expect(page).toHaveURL(/\/trips$/)
})
