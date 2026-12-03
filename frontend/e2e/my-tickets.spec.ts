import type { Page } from '@playwright/test'
import { ERROR_MESSAGES } from '../src/shared/errorMessages'
import { expect, loginAs, mockApi, test } from './fixtures'

const KTX = { id: 's-ktx', code: 'KTX_DHQG', name: 'KTX ĐHQG' }
const FPTU = { id: 's-fptu', code: 'FPTU_HCM', name: 'Đại học FPT' }

function booking(id: string, status: string, extra: Record<string, unknown> = {}) {
  return {
    bookingId: id,
    status,
    waitlistPosition: null,
    canCancel: true,
    boardedAt: null,
    cancelledAt: null,
    createdAt: '2026-12-01T10:00:00+07:00',
    trip: {
      id: `trip-${id}`,
      tripCode: `FB-20261205-M1-${id}`,
      serviceDate: '2026-12-05',
      slotKey: 'SLOT_1_MORNING',
      direction: 'TO_CAMPUS',
      originStop: KTX,
      destinationStop: FPTU,
      departureTime: '2026-12-05T06:30:00+07:00',
      vehicleLabel: '51B-101.01',
      vehicle: {
        id: 'veh-1',
        name: 'F-Bus 01',
        licensePlate: '51B-101.01',
        color: 'Trắng',
        capacity: 45,
        isActive: true,
      },
      status: 'OPEN',
    },
    ...extra,
  }
}

/** Trả dữ liệu khác nhau theo `statusGroup` và ghi lại các nhóm đã gọi. */
async function mockMyBookings(page: Page, byGroup: Record<string, unknown[]>) {
  const calledGroups: string[] = []
  await page.route('**/api/v1/bookings/my*', (route) => {
    const group = new URL(route.request().url()).searchParams.get('statusGroup') ?? 'ACTIVE'
    calledGroups.push(group)
    return route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: byGroup[group] ?? [], message: 'OK' }),
    })
  })
  return calledGroups
}

test.beforeEach(async ({ page }) => {
  await loginAs(page, 'STUDENT')
})

test('tab Đang hoạt động: tuyến, ngày giờ, ca, nhãn trạng thái và chú thích khóa hủy', async ({
  page,
}) => {
  await mockMyBookings(page, {
    ACTIVE: [
      booking('01', 'CONFIRMED'),
      booking('02', 'WAITLISTED', { waitlistPosition: 3, canCancel: false }),
    ],
  })

  await page.goto('/my-tickets')

  await expect(page.getByRole('tab', { name: 'Đang hoạt động' })).toHaveAttribute(
    'aria-selected',
    'true',
  )
  await expect(page.getByText('Đã có chỗ')).toBeVisible()
  await expect(page.getByText('Đang chờ #3')).toBeVisible()
  await expect(page.getByText('KTX ĐHQG')).toHaveCount(2)
  await expect(page.getByText('06:30')).toHaveCount(2)
  await expect(page.getByText('05/12/2026').first()).toBeVisible()
  // Chỉ vé canCancel = false mới có chú thích và nút Hủy vé bị disabled.
  await expect(page.getByText('Đã chốt danh sách, không thể hủy')).toHaveCount(1)
  const cancelButtons = page.getByRole('button', { name: 'Hủy vé' })
  await expect(cancelButtons).toHaveCount(2)
  await expect(cancelButtons.nth(0)).toBeEnabled()
  await expect(cancelButtons.nth(1)).toBeDisabled()
})

test('vé hiện biển số + màu + tên xe nổi bật; vé cũ chưa có xe rơi về nhãn vehicleLabel', async ({
  page,
}) => {
  await mockMyBookings(page, {
    ACTIVE: [
      booking('01', 'CONFIRMED'),
      booking('03', 'CONFIRMED', {
        trip: {
          id: 'trip-03',
          tripCode: 'FB-20261205-M1-03',
          serviceDate: '2026-12-05',
          slotKey: 'SLOT_1_MORNING',
          direction: 'TO_CAMPUS',
          originStop: KTX,
          destinationStop: FPTU,
          departureTime: '2026-12-05T06:30:00+07:00',
          vehicleLabel: 'XE-CU-01',
          vehicle: null,
          status: 'OPEN',
        },
      }),
    ],
  })

  await page.goto('/my-tickets')

  const badge = page.getByTestId('vehicle-badge')
  await expect(badge).toHaveCount(1)
  await expect(badge).toContainText('51B-101.01')
  await expect(badge).toContainText('Trắng')
  await expect(badge).toContainText('F-Bus 01')
  await expect(badge.getByText('51B-101.01')).toHaveClass(/font-mono/)
  await expect(page.getByText('XE-CU-01')).toBeVisible()
})

test('chuyển sang tab Lịch sử ⇒ gọi statusGroup=HISTORY và hiện vé đã đi / vắng / hủy / hết hạn', async ({
  page,
}) => {
  const calledGroups = await mockMyBookings(page, {
    ACTIVE: [booking('01', 'CONFIRMED')],
    HISTORY: [
      booking('11', 'BOARDED', { canCancel: false }),
      booking('12', 'NO_SHOW', { canCancel: false }),
      booking('13', 'CANCELLED', { canCancel: false }),
      booking('14', 'EXPIRED', { canCancel: false }),
    ],
  })

  await page.goto('/my-tickets')
  await page.getByRole('tab', { name: 'Lịch sử' }).click()

  await expect(page).toHaveURL(/statusGroup=HISTORY/)
  for (const label of ['Đã lên xe', 'Vắng mặt', 'Đã hủy', 'Hết hạn']) {
    await expect(page.getByText(label)).toBeVisible()
  }
  // Vé lịch sử không hiện chú thích khóa hủy.
  await expect(page.getByText('Đã chốt danh sách, không thể hủy')).toHaveCount(0)
  expect(calledGroups).toContain('HISTORY')
})

test('chưa có vé ⇒ hiện hướng dẫn và nút tới trang tra cứu', async ({ page }) => {
  await mockApi(page, '/bookings/my', [])

  await page.goto('/my-tickets')
  await expect(page.getByText('Bạn chưa có vé nào đang hoạt động.', { exact: false })).toBeVisible()
  await page.getByRole('link', { name: 'Tra cứu chuyến xe' }).click()

  await expect(page).toHaveURL(/\/trips$/)
})

test('API lỗi ⇒ hiện hộp thông báo lỗi, không hiện danh sách', async ({ page }) => {
  await mockApi(page, '/bookings/my', { code: 'INTERNAL_ERROR', message: 'boom' }, 500)

  await page.goto('/my-tickets')
  await expect(page.getByRole('alert')).toBeVisible()
  await expect(page.getByText('Đã có chỗ')).toHaveCount(0)
})

test('hủy vé thành công trước T-12h ⇒ mở confirm dialog, gọi API cancel và chuyển vé khỏi tab Đang hoạt động', async ({
  page,
}) => {
  const activeBookings = [booking('01', 'CONFIRMED')]
  const historyBookings: unknown[] = []

  await page.route('**/api/v1/bookings/my*', (route) => {
    const group = new URL(route.request().url()).searchParams.get('statusGroup') ?? 'ACTIVE'
    return route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: group === 'HISTORY' ? historyBookings : activeBookings,
        message: 'OK',
      }),
    })
  })

  let cancelCalled = false
  await page.route('**/api/v1/bookings/01/cancel', (route) => {
    cancelCalled = true
    const cancelled = activeBookings.shift()!
    historyBookings.push({
      ...cancelled,
      status: 'CANCELLED',
      canCancel: false,
      cancelledAt: '2026-12-02T12:00:00+07:00',
    })
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: {
          bookingId: '01',
          status: 'CANCELLED',
          cancelledAt: '2026-12-02T12:00:00+07:00',
        },
        message: 'OK',
      }),
    })
  })

  await page.goto('/my-tickets')
  await page.getByRole('button', { name: 'Hủy vé' }).click()

  await expect(page.getByRole('dialog')).toBeVisible()
  await expect(page.getByRole('dialog')).toContainText('nhường cho sinh viên đứng đầu hàng chờ')
  await page.getByRole('button', { name: 'Xác nhận hủy vé' }).click()

  expect(cancelCalled).toBe(true)
  await expect(page.getByRole('dialog')).not.toBeVisible()
  await expect(page.getByRole('status')).toContainText('Đã hủy vé tuyến KTX ĐHQG → Đại học FPT')
  await expect(page.getByText('Đã có chỗ')).toHaveCount(0)
})

test('API hủy vé trả CANCELLATION_WINDOW_CLOSED ⇒ hiện thông báo lỗi tiếng Việt trong dialog', async ({
  page,
}) => {
  await mockMyBookings(page, {
    ACTIVE: [booking('01', 'CONFIRMED')],
  })
  await mockApi(
    page,
    '/bookings/01/cancel',
    { code: 'CANCELLATION_WINDOW_CLOSED', message: 'window closed' },
    422,
  )

  await page.goto('/my-tickets')
  await page.getByRole('button', { name: 'Hủy vé' }).click()
  await page.getByRole('button', { name: 'Xác nhận hủy vé' }).click()

  await expect(page.getByRole('dialog').getByRole('alert')).toContainText(
    ERROR_MESSAGES.CANCELLATION_WINDOW_CLOSED,
  )
})

test('đổi chuyến thành công sang chuyến còn ghế cùng khung giờ', async ({ page }) => {
  let activeBookings = [booking('01', 'CONFIRMED')]

  await page.route('**/api/v1/bookings/my*', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: activeBookings, message: 'OK' }),
    }),
  )

  await page.route('**/api/v1/trips?*', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: [
          {
            id: 'trip-01',
            tripCode: 'FB-20261205-M1-01',
            serviceDate: '2026-12-05',
            slotKey: 'SLOT_1_MORNING',
            direction: 'TO_CAMPUS',
            originStop: KTX,
            destinationStop: FPTU,
            departureTime: '2026-12-05T06:30:00+07:00',
            vehicleLabel: '51B-101.01',
            capacity: 45,
            availableSeats: 5,
            waitlistCount: 0,
            status: 'OPEN',
            myBooking: null,
          },
          {
            id: 'trip-target',
            tripCode: 'FB-20261205-M1-02',
            serviceDate: '2026-12-05',
            slotKey: 'SLOT_1_MORNING',
            direction: 'TO_CAMPUS',
            originStop: { id: 's-vh', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
            destinationStop: FPTU,
            departureTime: '2026-12-05T06:45:00+07:00',
            vehicleLabel: '51B-202.02',
            capacity: 45,
            availableSeats: 8,
            waitlistCount: 0,
            status: 'OPEN',
            myBooking: null,
          },
          {
            id: 'trip-full',
            tripCode: 'FB-20261205-M1-FULL',
            serviceDate: '2026-12-05',
            slotKey: 'SLOT_1_MORNING',
            direction: 'TO_CAMPUS',
            originStop: { id: 's-gtvt', code: 'DH_GTVT', name: 'ĐH GTVT' },
            destinationStop: FPTU,
            departureTime: '2026-12-05T06:40:00+07:00',
            vehicleLabel: null,
            capacity: 45,
            availableSeats: 0,
            waitlistCount: 3,
            status: 'OPEN',
            myBooking: null,
          },
        ],
        message: 'OK',
      }),
    }),
  )

  let switchedTargetTripId: string | null = null
  await page.route('**/api/v1/bookings/01/switch-trip', (route) => {
    const body = route.request().postDataJSON() as { targetTripId: string }
    switchedTargetTripId = body.targetTripId
    activeBookings = [
      booking('09', 'CONFIRMED', {
        trip: {
          id: 'trip-target',
          tripCode: 'FB-20261205-M1-02',
          serviceDate: '2026-12-05',
          slotKey: 'SLOT_1_MORNING',
          direction: 'TO_CAMPUS',
          originStop: { id: 's-vh', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
          destinationStop: FPTU,
          departureTime: '2026-12-05T06:45:00+07:00',
          vehicleLabel: '51B-202.02',
          status: 'OPEN',
        },
      }),
    ]
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: {
          cancelledBookingId: '01',
          newBooking: { bookingId: '09', tripId: 'trip-target', status: 'CONFIRMED' },
        },
        message: 'OK',
      }),
    })
  })

  await page.goto('/my-tickets')
  await page.getByRole('button', { name: 'Đổi chuyến' }).click()

  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  // Chỉ hiện chuyến khác còn ghế (FB-20261205-M1-02), không hiện chuyến đầy (FULL)
  await expect(dialog.getByText('FB-20261205-M1-02')).toBeVisible()
  await expect(dialog.getByText('FB-20261205-M1-FULL')).toHaveCount(0)

  await dialog.getByRole('radio').click()
  await dialog.getByRole('button', { name: 'Xác nhận đổi chuyến' }).click()

  expect(switchedTargetTripId).toBe('trip-target')
  await expect(dialog).not.toBeVisible()
  await expect(page.getByRole('status')).toContainText(
    'Đã đổi sang chuyến FB-20261205-M1-02 thành công.',
  )
  await expect(page.getByText('Vinhomes Grand Park')).toBeVisible()
})

test('API đổi chuyến trả TARGET_TRIP_FULL ⇒ hiện thông báo lỗi tiếng Việt trong dialog', async ({
  page,
}) => {
  await mockMyBookings(page, {
    ACTIVE: [booking('01', 'CONFIRMED')],
  })
  await page.route('**/api/v1/trips?*', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: [
          {
            id: 'trip-target',
            tripCode: 'FB-20261205-M1-02',
            serviceDate: '2026-12-05',
            slotKey: 'SLOT_1_MORNING',
            direction: 'TO_CAMPUS',
            originStop: { id: 's-vh', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
            destinationStop: FPTU,
            departureTime: '2026-12-05T06:45:00+07:00',
            vehicleLabel: null,
            capacity: 45,
            availableSeats: 1,
            waitlistCount: 0,
            status: 'OPEN',
            myBooking: null,
          },
        ],
        message: 'OK',
      }),
    }),
  )
  await mockApi(
    page,
    '/bookings/01/switch-trip',
    { code: 'TARGET_TRIP_FULL', message: 'target trip full' },
    409,
  )

  await page.goto('/my-tickets')
  await page.getByRole('button', { name: 'Đổi chuyến' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByRole('button', { name: 'Xác nhận đổi chuyến' }).click()

  await expect(dialog.getByRole('alert')).toContainText(ERROR_MESSAGES.TARGET_TRIP_FULL)
})
