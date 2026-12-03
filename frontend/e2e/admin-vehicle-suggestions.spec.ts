import type { Page } from '@playwright/test'
import { ERROR_MESSAGES } from '../src/shared/errorMessages'
import { expect, loginAs, mockApi, test } from './fixtures'

const STOPS = [
  {
    id: 'stop-campus',
    code: 'FPTU_HCM',
    name: 'Đại học FPT TP.HCM',
    address: 'Khu CNC',
    isCampus: true,
    isActive: true,
  },
  {
    id: 'stop-vh',
    code: 'VINHOMES',
    name: 'Vinhomes Grand Park',
    address: 'Cổng chính',
    isCampus: false,
    isActive: true,
  },
]

const BIG = { id: 'veh-big', name: 'Xe 45 chỗ', licensePlate: '51B-111.11', capacity: 45 }
const SMALL = { id: 'veh-small', name: 'Xe 16 chỗ', licensePlate: '51B-222.22', capacity: 16 }
const HUGE = { id: 'veh-huge', name: 'Xe 50 chỗ', licensePlate: '51B-333.33', capacity: 50 }

const FUEL_SAVING = {
  tripId: 'trip-fuel',
  tripCode: 'FB-FUEL-01',
  kind: 'FUEL_SAVING',
  currentVehicle: BIG,
  suggestedVehicle: SMALL,
  reason: 'Chuyến có 7 vé; xe 16 chỗ vẫn chừa 9 ghế, tiết kiệm khoảng 60% tiền xăng.',
  // Schema ghi `number | string` (int64) nên giao diện phải chịu được cả chuỗi.
  estimatedSavingVnd: '39600',
}

const WAITLIST_RESCUE = {
  tripId: 'trip-rescue',
  tripCode: 'FB-RESCUE-01',
  kind: 'WAITLIST_RESCUE',
  currentVehicle: SMALL,
  suggestedVehicle: HUGE,
  reason: 'Đang có 3 người trong hàng chờ; xe 50 chỗ giúp 3 người có chỗ.',
  estimatedSavingVnd: null,
}

function tripAfterChange(tripId: string, tripCode: string, vehicle: typeof SMALL) {
  return {
    id: tripId,
    tripCode,
    serviceDate: '2099-01-01',
    slotKey: 'SLOT_1_MORNING',
    direction: 'TO_CAMPUS',
    originStop: STOPS[1],
    destinationStop: STOPS[0],
    departureTime: '2099-01-01T06:00:00+07:00',
    vehicleLabel: `${vehicle.name} (${vehicle.licensePlate})`,
    vehicle: { ...vehicle, color: 'Cam', isActive: true },
    capacity: vehicle.capacity,
    availableSeats: 5,
    waitlistCount: 0,
    status: 'OPEN',
    myBooking: null,
  }
}

async function openAdminTripsPage(page: Page) {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', STOPS)
  await mockApi(page, '/trips', [])
}

test('gợi ý đổi xe: hiện thẻ đúng nội dung, Bỏ qua chỉ ẩn thẻ, Áp dụng gửi đúng body rồi làm mới danh sách', async ({
  page,
}) => {
  await openAdminTripsPage(page)

  let suggestions: unknown[] = [FUEL_SAVING, WAITLIST_RESCUE]
  const requestedDates: Array<string | null> = []
  const patches: Array<{ tripId: string; body: { vehicleId: string; reason: string } }> = []

  await page.route('**/api/v1/admin/vehicle-suggestions*', (route) => {
    requestedDates.push(new URL(route.request().url()).searchParams.get('serviceDate'))
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: suggestions, message: 'OK' }),
    })
  })
  await page.route('**/api/v1/admin/trips/*/vehicle', (route) => {
    const tripId = route.request().url().split('/').slice(-2)[0]
    patches.push({ tripId, body: route.request().postDataJSON() })
    suggestions = suggestions.filter((s) => (s as { tripId: string }).tripId !== tripId)
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: tripAfterChange(tripId, 'FB-FUEL-01', SMALL),
        message: 'OK',
      }),
    })
  })

  await page.goto('/admin/trips')

  const panel = page.getByTestId('vehicle-suggestions')
  const cards = panel.getByTestId('vehicle-suggestion-card')
  await expect(cards).toHaveCount(2)

  // Ngày gợi ý = ngày đang xem trên trang
  const shownDate = await page.getByLabel('Lọc danh sách chuyến theo ngày').inputValue()
  expect(requestedDates[0]).toBe(shownDate)

  const fuelCard = cards.filter({ hasText: 'FB-FUEL-01' })
  await expect(fuelCard).toContainText('Tiết kiệm xăng')
  await expect(fuelCard).toContainText('51B-111.11 (45 ghế)')
  await expect(fuelCard).toContainText('51B-222.22 (16 ghế)')
  await expect(fuelCard).toContainText('xe 16 chỗ vẫn chừa 9 ghế')
  await expect(fuelCard).toContainText('Tiết kiệm xăng ước tính: ~39.600 đồng')

  const rescueCard = cards.filter({ hasText: 'FB-RESCUE-01' })
  await expect(rescueCard).toContainText('Cứu hàng chờ')
  await expect(rescueCard).toContainText('51B-333.33 (50 ghế)')
  await expect(rescueCard).not.toContainText('ước tính')

  // Bỏ qua: ẩn thẻ, không gọi API đổi xe
  await rescueCard.getByRole('button', { name: 'Bỏ qua' }).click()
  await expect(cards).toHaveCount(1)
  expect(patches).toHaveLength(0)

  // Đổi ngày rồi quay lại: thẻ đã bỏ qua hiện lại vì phiên của ngày đó được làm mới
  await page.getByRole('button', { name: 'Hôm nay' }).click()
  await page.getByRole('button', { name: 'Ngày mai' }).click()
  await expect(cards.filter({ hasText: 'FB-RESCUE-01' })).toHaveCount(1)

  // Áp dụng: gửi đúng xe gợi ý và lý do tự điền, hiện thông báo, thẻ biến mất sau khi làm mới
  await cards.filter({ hasText: 'FB-FUEL-01' }).getByRole('button', { name: 'Áp dụng' }).click()

  await expect(page.getByRole('status')).toContainText(
    'Đã đổi xe cho chuyến FB-FUEL-01 sang 51B-222.22 theo gợi ý hệ thống.',
  )
  expect(patches).toHaveLength(1)
  expect(patches[0].tripId).toBe('trip-fuel')
  expect(patches[0].body.vehicleId).toBe('veh-small')
  expect(patches[0].body.reason).toMatch(/^Gợi ý hệ thống: /)
  expect(patches[0].body.reason).toContain('xe 16 chỗ vẫn chừa 9 ghế')
  await expect(cards.filter({ hasText: 'FB-FUEL-01' })).toHaveCount(0)
  await expect(cards).toHaveCount(1)
})

test('gợi ý đổi xe: ngày không có gợi ý hiện trạng thái rỗng', async ({ page }) => {
  await openAdminTripsPage(page)

  await page.goto('/admin/trips')

  await expect(page.getByTestId('vehicle-suggestions')).toContainText(
    'Chưa có gợi ý đổi xe cho ngày này.',
  )
  await expect(page.getByTestId('vehicle-suggestion-card')).toHaveCount(0)
})

test('Áp dụng gặp VEHICLE_CONFLICT ⇒ hiện câu tiếng Việt trong thẻ và giữ nguyên thẻ', async ({
  page,
}) => {
  await openAdminTripsPage(page)
  await mockApi(page, '/admin/vehicle-suggestions', [FUEL_SAVING])
  await mockApi(
    page,
    '/admin/trips/trip-fuel/vehicle',
    { code: 'VEHICLE_CONFLICT', message: 'conflict' },
    409,
  )

  await page.goto('/admin/trips')

  const card = page.getByTestId('vehicle-suggestion-card')
  await card.getByRole('button', { name: 'Áp dụng' }).click()

  await expect(card.getByRole('alert')).toContainText(ERROR_MESSAGES.VEHICLE_CONFLICT)
  await expect(card).toHaveCount(1)
  await expect(card.getByRole('button', { name: 'Áp dụng' })).toBeEnabled()
})

test('tải gợi ý lỗi 403 hoặc 500 ⇒ hiện câu tiếng Việt trong khung gợi ý, phần còn lại của trang vẫn dùng được', async ({
  page,
}) => {
  await openAdminTripsPage(page)
  await mockApi(
    page,
    '/admin/vehicle-suggestions',
    { code: 'FORBIDDEN_ROLE', message: 'forbidden' },
    403,
  )

  await page.goto('/admin/trips')

  const panel = page.getByTestId('vehicle-suggestions')
  await expect(panel.getByRole('alert')).toContainText(ERROR_MESSAGES.FORBIDDEN_ROLE)
  await expect(page.getByRole('heading', { name: 'Mở & theo dõi chuyến xe' })).toBeVisible()

  await mockApi(
    page,
    '/admin/vehicle-suggestions',
    { code: 'INTERNAL_ERROR', message: 'boom' },
    500,
  )
  await page.reload()

  await expect(panel.getByRole('alert')).toContainText(ERROR_MESSAGES.INTERNAL_ERROR)
})
