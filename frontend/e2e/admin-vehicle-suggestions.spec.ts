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

// BR-30: số liệu trước/sau theo 05-API-SPEC §6.5.
const MINI = { id: 'veh-mini', name: 'Xe mini', licensePlate: '51B-444.44', capacity: 2 }

const RESCUE_WITH_COMPARISON = {
  tripId: 'trip-cmp-rescue',
  tripCode: 'FB-CMP-RESCUE',
  kind: 'WAITLIST_RESCUE',
  currentVehicle: MINI,
  suggestedVehicle: SMALL,
  reason: 'Đang có 1 người trong hàng chờ; xe 16 chỗ giúp 1 người có chỗ.',
  estimatedSavingVnd: null,
  comparison: {
    before: {
      vehicle: MINI,
      confirmedCount: 2,
      waitlistedCount: 1,
      servedCount: 2,
      unservedCount: 1,
      fuelCostVnd: 7920,
      estimatedArrivalTime: '2099-01-01T06:07:00+07:00',
    },
    after: {
      vehicle: SMALL,
      confirmedCount: 3,
      waitlistedCount: 0,
      servedCount: 3,
      unservedCount: 0,
      fuelCostVnd: '11880',
      estimatedArrivalTime: '2099-01-01T06:07:00+07:00',
    },
    delta: { servedCount: 1, fuelCostVnd: '3960', etaMinutes: 0 },
    etaWarning: 'Giờ đến theo vận tốc xe lệch 23 phút so với thời gian tuyến.',
  },
}

const FUEL_WITH_COMPARISON = {
  ...FUEL_SAVING,
  tripId: 'trip-cmp-fuel',
  tripCode: 'FB-CMP-FUEL',
  comparison: {
    before: {
      ...RESCUE_WITH_COMPARISON.comparison.before,
      vehicle: BIG,
      confirmedCount: 7,
      waitlistedCount: 0,
      servedCount: 7,
      unservedCount: 0,
      fuelCostVnd: 66000,
    },
    after: {
      ...RESCUE_WITH_COMPARISON.comparison.after,
      vehicle: SMALL,
      confirmedCount: 7,
      servedCount: 7,
      fuelCostVnd: 26400,
    },
    delta: { servedCount: 0, fuelCostVnd: -39600, etaMinutes: 0 },
    etaWarning: null,
  },
}

test('So sánh Trước/Sau: cứu hàng chờ hiện số được phục vụ tăng, chi phí tăng (cam), Esc đóng, Áp dụng đổi xe và đóng dialog', async ({
  page,
}) => {
  await openAdminTripsPage(page)
  let suggestions: unknown[] = [RESCUE_WITH_COMPARISON, FUEL_WITH_COMPARISON]
  const patches: Array<{ tripId: string; body: { vehicleId: string; reason: string } }> = []
  await page.route('**/api/v1/admin/vehicle-suggestions*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: suggestions, message: 'OK' }),
    }),
  )
  await page.route('**/api/v1/admin/trips/*/vehicle', (route) => {
    const tripId = route.request().url().split('/').slice(-2)[0]
    patches.push({ tripId, body: route.request().postDataJSON() })
    suggestions = suggestions.filter((s) => (s as { tripId: string }).tripId !== tripId)
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: tripAfterChange(tripId, 'FB-CMP-RESCUE', SMALL),
        message: 'OK',
      }),
    })
  })

  await page.goto('/admin/trips')

  const cards = page.getByTestId('vehicle-suggestion-card')
  const rescueCard = cards.filter({ hasText: 'FB-CMP-RESCUE' })
  await rescueCard.getByRole('button', { name: 'So sánh' }).click()

  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  await expect(dialog).toContainText('So sánh trước / sau — FB-CMP-RESCUE')
  await expect(dialog.getByRole('row', { name: /Được phục vụ/ })).toContainText('2 sinh viên')
  await expect(dialog.getByRole('row', { name: /Được phục vụ/ })).toContainText('3 sinh viên')
  await expect(dialog.getByRole('row', { name: /Còn chờ/ })).toContainText('1 sinh viên')
  await expect(dialog.getByRole('row', { name: /Tiền xăng/ })).toContainText('~7.920 đ')
  await expect(dialog.getByRole('row', { name: /Tiền xăng/ })).toContainText('~11.880 đ')
  const delta = dialog.getByTestId('comparison-delta')
  await expect(delta).toHaveAttribute('data-tone', 'cost-up')
  await expect(delta).toContainText('+1 sinh viên được phục vụ')
  await expect(delta).toContainText(
    'Tốn thêm ~3.960 đ (ước tính) để phục vụ thêm 1 sinh viên đang chờ.',
  )
  await expect(dialog).toContainText('lệch 23 phút')

  // Bàn phím: Esc đóng dialog, không đổi xe
  await page.keyboard.press('Escape')
  await expect(dialog).toBeHidden()
  expect(patches).toHaveLength(0)

  await rescueCard.getByRole('button', { name: 'So sánh' }).click()
  await dialog.getByRole('button', { name: 'Áp dụng' }).click()

  await expect(dialog).toBeHidden()
  expect(patches).toHaveLength(1)
  expect(patches[0].tripId).toBe('trip-cmp-rescue')
  expect(patches[0].body.vehicleId).toBe('veh-small')
  expect(patches[0].body.reason).toMatch(/^Gợi ý hệ thống: /)
  await expect(rescueCard).toHaveCount(0)

  // Tiết kiệm xăng: chi phí giảm (xanh), không ai mất chỗ; Bỏ qua trong dialog ẩn thẻ
  const fuelCard = cards.filter({ hasText: 'FB-CMP-FUEL' })
  await fuelCard.getByRole('button', { name: 'So sánh' }).click()
  await expect(dialog.getByTestId('comparison-delta')).toHaveAttribute('data-tone', 'cost-down')
  await expect(dialog).toContainText(
    'Tiết kiệm ~39.600 đ (ước tính), vẫn chừa 9 ghế; không ai mất chỗ.',
  )
  await dialog.getByRole('button', { name: 'Bỏ qua' }).click()
  await expect(dialog).toBeHidden()
  await expect(fuelCard).toHaveCount(0)
  expect(patches).toHaveLength(1)
})

test('So sánh: gợi ý cũ không có comparison thì không hiện nút So sánh', async ({ page }) => {
  await openAdminTripsPage(page)
  await mockApi(page, '/admin/vehicle-suggestions', [FUEL_SAVING])

  await page.goto('/admin/trips')

  const card = page.getByTestId('vehicle-suggestion-card')
  await expect(card).toHaveCount(1)
  await expect(card.getByRole('button', { name: 'So sánh' })).toHaveCount(0)
})

test('Thiếu xe: hiện thẻ Thiếu xe (NO_SOLUTION), không có nút Áp dụng hay So sánh', async ({
  page,
}) => {
  await openAdminTripsPage(page)
  await mockApi(page, '/admin/vehicle-suggestions', [
    {
      tripId: 'trip-no-sol',
      tripCode: 'FB-NO-SOL-01',
      kind: 'NO_SOLUTION',
      currentVehicle: SMALL,
      suggestedVehicle: null,
      reason: 'Có 4 người chờ nhưng không còn xe trống đủ chỗ: thiếu 4 ghế.',
      estimatedSavingVnd: null,
      comparison: {
        before: {
          vehicle: SMALL,
          confirmedCount: 16,
          waitlistedCount: 4,
          servedCount: 16,
          unservedCount: 4,
          fuelCostVnd: 26400,
          estimatedArrivalTime: '2099-01-01T06:20:00+07:00',
        },
        after: null,
        delta: null,
        etaWarning: null,
      },
    },
  ])

  await page.goto('/admin/trips')

  const card = page.getByTestId('vehicle-suggestion-card')
  await expect(card).toHaveCount(1)
  await expect(card).toContainText('FB-NO-SOL-01')
  await expect(card).toContainText('Thiếu xe')
  await expect(card).toContainText('Không có xe phù hợp')
  await expect(card).toContainText('thiếu 4 ghế')
  await expect(card.getByRole('button', { name: 'Áp dụng' })).toHaveCount(0)
  await expect(card.getByRole('button', { name: 'So sánh' })).toHaveCount(0)
  await expect(card.getByRole('button', { name: 'Bỏ qua' })).toBeVisible()
})

test('Tranh xe: chỉ 1 chuyến được gợi ý Cứu hàng chờ, chuyến kia Thiếu xe; Áp dụng cập nhật chuyến và xóa thẻ', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', STOPS)

  let trips = [
    {
      ...tripAfterChange('trip-contend-x', 'FB-CONTEND-X', SMALL),
      capacity: SMALL.capacity,
      availableSeats: 0,
      waitlistCount: 3,
    },
    {
      ...tripAfterChange('trip-contend-y', 'FB-CONTEND-Y', SMALL),
      capacity: SMALL.capacity,
      availableSeats: 0,
      waitlistCount: 2,
    },
  ]

  let suggestions: unknown[] = [
    {
      tripId: 'trip-contend-x',
      tripCode: 'FB-CONTEND-X',
      kind: 'WAITLIST_RESCUE',
      currentVehicle: SMALL,
      suggestedVehicle: HUGE,
      reason:
        'Đang có 3 người trong hàng chờ; xe 50 chỗ giúp 3 người có chỗ, tốn thêm ~11.000 đ để phục vụ thêm 3 sinh viên.',
      estimatedSavingVnd: null,
    },
    {
      tripId: 'trip-contend-y',
      tripCode: 'FB-CONTEND-Y',
      kind: 'NO_SOLUTION',
      currentVehicle: SMALL,
      suggestedVehicle: null,
      reason: 'Có 2 người chờ nhưng không còn xe trống đủ chỗ: thiếu 2 ghế.',
      estimatedSavingVnd: null,
    },
  ]

  await page.route('**/api/v1/trips*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips, message: 'OK' }),
    }),
  )
  await page.route('**/api/v1/admin/vehicle-suggestions*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: suggestions, message: 'OK' }),
    }),
  )
  await page.route('**/api/v1/admin/trips/trip-contend-x/vehicle', (route) => {
    const updated = {
      ...tripAfterChange('trip-contend-x', 'FB-CONTEND-X', HUGE),
      capacity: HUGE.capacity,
      availableSeats: 31,
      waitlistCount: 0,
    }
    trips = trips.map((t) => (t.id === 'trip-contend-x' ? updated : t))
    suggestions = suggestions.filter((s) => (s as { tripId: string }).tripId !== 'trip-contend-x')
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: updated, message: 'OK' }),
    })
  })

  await page.goto('/admin/trips')

  const cards = page.getByTestId('vehicle-suggestion-card')
  await expect(cards).toHaveCount(2)

  const winnerCard = cards.filter({ hasText: 'FB-CONTEND-X' })
  const loserCard = cards.filter({ hasText: 'FB-CONTEND-Y' })
  await expect(winnerCard).toContainText('Cứu hàng chờ')
  await expect(winnerCard).toContainText('51B-333.33 (50 ghế)')
  await expect(loserCard).toContainText('Thiếu xe')
  await expect(loserCard.getByRole('button', { name: 'Áp dụng' })).toHaveCount(0)

  await winnerCard.getByRole('button', { name: 'Áp dụng' }).click()

  await expect(page.getByRole('status')).toContainText(
    'Đã đổi xe cho chuyến FB-CONTEND-X sang 51B-333.33 theo gợi ý hệ thống.',
  )
  await expect(winnerCard).toHaveCount(0)
  await expect(loserCard).toHaveCount(1)
  // Bảng (desktop) và thẻ (mobile) cùng render, chỉ một bên hiển thị ⇒ lấy dòng chuyến X đang hiển thị.
  const tripX = page
    .locator('[data-testid="admin-trips-table"] tr, [data-testid="admin-trip-card"]')
    .filter({ hasText: 'FB-CONTEND-X', visible: true })
  await expect(tripX).toContainText('51B-333.33')
})

test('ETA lệch: hiển thị cảnh báo trong dialog So sánh khi vượt ngưỡng và ẩn khi trong ngưỡng', async ({
  page,
}) => {
  await openAdminTripsPage(page)
  const warnText =
    'Giờ đến theo vận tốc xe (15 km/h) lệch ~20 phút so với tuyến đường (20 phút); kiểm tra lại vận tốc khai báo.'

  await mockApi(page, '/admin/vehicle-suggestions', [
    {
      ...RESCUE_WITH_COMPARISON,
      tripId: 'trip-eta-warn',
      tripCode: 'FB-ETA-WARN',
      comparison: {
        ...RESCUE_WITH_COMPARISON.comparison,
        etaWarning: warnText,
      },
    },
    {
      ...FUEL_WITH_COMPARISON,
      tripId: 'trip-eta-ok',
      tripCode: 'FB-ETA-OK',
      comparison: {
        ...FUEL_WITH_COMPARISON.comparison,
        etaWarning: null,
      },
    },
  ])

  await page.goto('/admin/trips')

  const cards = page.getByTestId('vehicle-suggestion-card')
  await cards.filter({ hasText: 'FB-ETA-WARN' }).getByRole('button', { name: 'So sánh' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  await expect(dialog.getByRole('status')).toContainText(warnText)
  await page.keyboard.press('Escape')
  await expect(dialog).toBeHidden()

  await cards.filter({ hasText: 'FB-ETA-OK' }).getByRole('button', { name: 'So sánh' }).click()
  await expect(dialog).toBeVisible()
  await expect(dialog.getByRole('status')).toHaveCount(0)
})
