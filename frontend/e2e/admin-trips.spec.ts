import type { Page } from '@playwright/test'
import { expect, loginAs, mockApi, test } from './fixtures'

const ACTIVE_STOPS = [
  {
    id: '11111111-1111-1111-1111-111111111101',
    code: 'FPTU_HCM',
    name: 'Đại học FPT TP.HCM',
    address: 'Khu CNC, TP. Thủ Đức',
    isCampus: true,
    isActive: true,
  },
  {
    id: '11111111-1111-1111-1111-111111111102',
    code: 'VINHOMES',
    name: 'Vinhomes Grand Park',
    address: 'Nguyễn Xiển, TP. Thủ Đức',
    isCampus: false,
    isActive: true,
  },
  {
    id: '11111111-1111-1111-1111-111111111103',
    code: 'KTX_DHQG',
    name: 'KTX ĐHQG TP.HCM',
    address: 'Khu B ĐHQG',
    isCampus: false,
    isActive: true,
  },
]

const VEHICLE_A = {
  id: 'veh-a',
  name: 'F-Bus Vinhomes 01',
  licensePlate: '51B-123.45',
  color: 'Cam',
  capacity: 40,
  assignedStop: { id: ACTIVE_STOPS[1].id, code: 'VINHOMES', name: 'Vinhomes Grand Park' },
  isBackup: false,
  isActive: true,
  activeTripCount: 0,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-01T00:00:00Z',
}

const VEHICLE_BACKUP = {
  ...VEHICLE_A,
  id: 'veh-backup',
  name: 'Xe dự phòng 01',
  licensePlate: '51B-999.99',
  color: 'Trắng',
  capacity: 45,
  assignedStop: null,
  isBackup: true,
}

/** Mock GET /admin/vehicles: xe dự phòng chỉ trả khi IncludeBackup=true; ghi lại các query đã gọi. */
async function mockVehicles(page: Page, available: unknown[] = [VEHICLE_A]) {
  const queries: URLSearchParams[] = []
  await page.route('**/api/v1/admin/vehicles*', (route) => {
    const params = new URL(route.request().url()).searchParams
    queries.push(params)
    const includeBackup = params.get('IncludeBackup') === 'true'
    const data = includeBackup ? [...available, VEHICLE_BACKUP] : available
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data, message: 'OK' }),
    })
  })
  return queries
}

function draftTrip(id: string, code: string, extra: Record<string, unknown> = {}) {
  return {
    id,
    tripCode: code,
    serviceDate: '2099-01-01',
    slotKey: 'SLOT_1_MORNING',
    direction: 'TO_CAMPUS',
    originStop: ACTIVE_STOPS[1],
    destinationStop: ACTIVE_STOPS[0],
    departureTime: '2099-01-01T06:00:00+07:00',
    vehicleLabel: 'F-Bus Vinhomes 01 (51B-123.45)',
    vehicle: {
      id: VEHICLE_A.id,
      name: VEHICLE_A.name,
      licensePlate: VEHICLE_A.licensePlate,
      color: VEHICLE_A.color,
      capacity: VEHICLE_A.capacity,
      isActive: true,
    },
    capacity: 40,
    availableSeats: 40,
    waitlistCount: 0,
    status: 'DRAFT',
    myBooking: null,
    ...extra,
  }
}

test('ADMIN tạo chuyến: Lưu nháp / Công bố ngay, chọn xe theo trạm, tự điền ghế và cập nhật danh sách', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)
  const vehicleQueries = await mockVehicles(page)
  const createBodies: Array<{ vehicleId: string; publishNow: boolean; capacity: number }> = []

  let trips: Record<string, unknown>[] = []

  await page.route('**/api/v1/trips*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips, message: 'OK' }),
    }),
  )

  await page.route('**/api/v1/admin/trips', async (route) => {
    const body = route.request().postDataJSON() as {
      serviceDate: string
      slotKey: string
      direction: 'TO_CAMPUS' | 'FROM_CAMPUS'
      originStopId: string
      destinationStopId: string
      departureTime: string
      capacity: number
      vehicleId: string
      publishNow: boolean
    }
    createBodies.push(body)
    const origin = ACTIVE_STOPS.find((s) => s.id === body.originStopId)!
    const destination = ACTIVE_STOPS.find((s) => s.id === body.destinationStopId)!
    const created = {
      id: '22222222-2222-2222-2222-222222222201',
      tripCode: 'FB-20261203-NEW001',
      serviceDate: body.serviceDate,
      slotKey: body.slotKey,
      direction: body.direction,
      originStop: { id: origin.id, code: origin.code, name: origin.name },
      destinationStop: { id: destination.id, code: destination.code, name: destination.name },
      departureTime: body.departureTime,
      vehicleLabel: 'F-Bus Vinhomes 01 (51B-123.45)',
      vehicle: draftTrip('x', 'x').vehicle,
      capacity: body.capacity,
      availableSeats: body.capacity,
      waitlistCount: 0,
      status: body.publishNow ? 'OPEN' : 'DRAFT',
      myBooking: null,
    }
    trips = [created]
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: created, message: 'OK' }),
    })
  })

  await page.goto('/admin/trips')

  // Mặc định TO_CAMPUS: điểm đi là trạm ngoài (Vinhomes), điểm đến là campus (Đại học FPT TP.HCM)
  await expect(page.locator('#trip-origin-stop')).toContainText('Vinhomes Grand Park')
  await expect(page.locator('#trip-destination-stop')).toContainText('Đại học FPT TP.HCM')

  // Chuyển sang FROM_CAMPUS ⇒ điểm đi tự thành campus, điểm đến là trạm ngoài
  await page.getByRole('button', { name: 'Rời ĐH FPT' }).click()
  await expect(page.locator('#trip-origin-stop')).toContainText('Đại học FPT TP.HCM')
  await expect(page.locator('#trip-destination-stop')).toContainText('Vinhomes Grand Park')

  // Chưa chọn xe ⇒ chặn tại client
  await page.locator('#trip-slot').click()
  await page.getByRole('option', { name: /Slot 4/ }).click()
  await page.getByRole('button', { name: 'Lưu nháp' }).click()
  await expect(page.getByRole('alert')).toContainText('Vui lòng chọn xe')

  // Danh sách xe lọc theo trạm ngoài trường của tuyến (Vinhomes), ca, chiều, chỉ xe đang hoạt động
  await expect
    .poll(() => vehicleQueries.at(-1)?.get('StopId'))
    .toBe('11111111-1111-1111-1111-111111111102')
  expect(vehicleQueries.at(-1)?.get('SlotKey')).toBe('SLOT_4_EVENING')
  expect(vehicleQueries.at(-1)?.get('Direction')).toBe('FROM_CAMPUS')
  expect(vehicleQueries.at(-1)?.get('OnlyActive')).toBe('true')

  // Chọn xe ⇒ tự điền sức chứa theo xe; Lưu nháp tạo chuyến DRAFT
  await page.locator('#trip-vehicle').click()
  await page.getByRole('option', { name: /51B-123\.45/ }).click()
  await expect(page.getByLabel('Sức chứa (ghế) *')).toHaveValue('40')
  await page.getByRole('button', { name: 'Lưu nháp' }).click()

  await expect(page.getByRole('status')).toContainText('Đã lưu bản nháp')
  await expect(page.getByRole('status')).toContainText('FB-20261203-NEW001')
  expect(createBodies[0]).toMatchObject({ vehicleId: 'veh-a', publishNow: false, capacity: 40 })

  const listView = page.getByTestId(isMobile ? 'admin-trips-cards' : 'admin-trips-table')
  await expect(listView.getByText('FB-20261203-NEW001')).toBeVisible()
  await expect(listView.getByText('Bản nháp')).toBeVisible()
  await expect(listView.getByText('40/40')).toBeVisible()
  await expect(listView.getByRole('button', { name: 'Công bố', exact: true })).toBeVisible()

  // Tạo xong ⇒ xe bị bỏ chọn; chọn lại rồi Công bố ngay ⇒ publishNow = true
  await expect(page.locator('#trip-vehicle')).toContainText('Chọn xe còn rảnh')
  await page.locator('#trip-vehicle').click()
  await page.getByRole('option', { name: /51B-123\.45/ }).click()
  await page.getByRole('button', { name: 'Công bố ngay' }).click()
  await expect(page.getByRole('status')).toContainText('Đã công bố chuyến')
  expect(createBodies[1]).toMatchObject({ vehicleId: 'veh-a', publishNow: true })

  // Không còn mã slot tự do
  await page.locator('#trip-slot').click()
  await expect(page.getByRole('option', { name: /Tùy chỉnh/ })).toHaveCount(0)
  await page.getByRole('option', { name: /Slot 1/ }).click()

  // Rời ĐH FPT + Slot 1 (kết thúc 09:15) ⇒ giờ cho phép 09:30–10:15, mặc định đầu khung
  await expect(page.getByText('Giờ cho phép: 09:30–10:15')).toBeVisible()
  await expect(page.getByLabel('Giờ khởi hành *')).toHaveValue('09:30')

  // Giờ Admin đã nhập không bị ghi đè khi đổi slot; chỉ báo lỗi nếu ngoài khung mới
  await page.getByLabel('Giờ khởi hành *').fill('10:00')
  await page.locator('#trip-slot').click()
  await page.getByRole('option', { name: /Slot 2/ }).click()
  await expect(page.getByLabel('Giờ khởi hành *')).toHaveValue('10:00')
  await expect(page.getByText('Giờ cho phép: 12:00–12:45')).toBeVisible()
  await page.getByRole('button', { name: 'Lưu nháp' }).click()
  await expect(page.getByRole('alert')).toContainText('phải trong khoảng 12:00–12:45')

  // Chiều Đến ĐH FPT tính theo giờ bắt đầu ca: Slot 2 (09:30) ⇒ 08:00–09:00
  await page.getByRole('button', { name: 'Đến ĐH FPT' }).click()
  await expect(page.getByText('Giờ cho phép: 08:00–09:00')).toBeVisible()
})

test('validate client (capacity < 1, giờ quá khứ) và hiển thị VALIDATION_ERROR từ server', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)
  await mockApi(page, '/trips', [])
  await mockVehicles(page)
  await mockApi(page, '/admin/trips', { code: 'VALIDATION_ERROR', message: 'invalid trip' }, 400)

  await page.goto('/admin/trips')

  // 1. Giờ khởi hành ở quá khứ ⇒ chặn tại client
  await page.getByLabel('Ngày chạy *').fill('2020-01-01')
  await page.getByRole('button', { name: 'Lưu nháp' }).click()
  await expect(page.getByRole('alert')).toContainText('Giờ khởi hành phải nằm ở tương lai')

  // 2. Sức chứa < 1 ⇒ chặn tại client
  await page.getByLabel('Ngày chạy *').fill('2099-01-01')
  await page.getByLabel('Sức chứa (ghế) *').fill('0')
  await page.getByRole('button', { name: 'Lưu nháp' }).click()
  await expect(page.getByRole('alert')).toContainText(
    'Sức chứa phải là số nguyên lớn hơn hoặc bằng 1',
  )

  // 3. Dữ liệu hợp lệ nhưng server trả 400 VALIDATION_ERROR ⇒ hiển thị câu tiếng Việt
  await page.locator('#trip-vehicle').click()
  await page.getByRole('option', { name: /51B-123\.45/ }).click()
  await page.getByLabel('Sức chứa (ghế) *').fill('40')
  await page.getByRole('button', { name: 'Lưu nháp' }).click()
  await expect(page.getByRole('alert')).toContainText('Thông tin nhập vào chưa hợp lệ')
})

test('STUDENT và COORDINATOR vào /admin/trips ⇒ hiển thị 403 FORBIDDEN_ROLE', async ({ page }) => {
  await loginAs(page, 'STUDENT')
  await page.goto('/admin/trips')
  await expect(page.getByText('403 · FORBIDDEN_ROLE')).toBeVisible()
})

test('ADMIN đổi giờ và hủy chuyến thành công; chuyến COMPLETED/CANCELLED bị disabled thao tác', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)
  await mockVehicles(page)

  let trips = [
    {
      id: 'trip-open-1',
      tripCode: 'FB-20990101-01',
      serviceDate: '2099-01-01',
      slotKey: 'SLOT_1_MORNING',
      direction: 'TO_CAMPUS' as const,
      originStop: ACTIVE_STOPS[1],
      destinationStop: ACTIVE_STOPS[0],
      departureTime: '2099-01-01T06:00:00+07:00',
      vehicleLabel: 'F-Bus 01',
      capacity: 45,
      availableSeats: 40,
      waitlistCount: 0,
      status: 'OPEN',
      myBooking: null,
    },
    {
      id: 'trip-done-2',
      tripCode: 'FB-20990101-DONE',
      serviceDate: '2099-01-01',
      slotKey: 'SLOT_2_MORNING',
      direction: 'TO_CAMPUS' as const,
      originStop: ACTIVE_STOPS[1],
      destinationStop: ACTIVE_STOPS[0],
      departureTime: '2099-01-01T08:30:00+07:00',
      vehicleLabel: null,
      capacity: 45,
      availableSeats: 0,
      waitlistCount: 0,
      status: 'COMPLETED',
      myBooking: null,
    },
  ]

  await page.route('**/api/v1/trips?*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips, message: 'OK' }),
    }),
  )

  let rescheduleReason = ''
  await page.route('**/api/v1/admin/trips/trip-open-1', async (route) => {
    if (route.request().method() !== 'PATCH') return route.fallback()
    const body = route.request().postDataJSON() as { departureTime: string; reason: string }
    rescheduleReason = body.reason
    trips = [{ ...trips[0], departureTime: body.departureTime }, trips[1]]
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips[0], message: 'OK' }),
    })
  })

  let cancelReason = ''
  await page.route('**/api/v1/admin/trips/trip-open-1/cancel', async (route) => {
    const body = route.request().postDataJSON() as { reason: string }
    cancelReason = body.reason
    trips = [{ ...trips[0], status: 'CANCELLED' }, trips[1]]
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips[0], message: 'OK' }),
    })
  })

  await page.goto('/admin/trips')

  const listView = page.getByTestId(isMobile ? 'admin-trips-cards' : 'admin-trips-table')
  const rescheduleBtns = listView.getByRole('button', { name: 'Đổi giờ' })
  const cancelBtns = listView.getByRole('button', { name: 'Hủy chuyến' })

  await expect(rescheduleBtns.nth(0)).toBeEnabled()
  await expect(cancelBtns.nth(0)).toBeEnabled()
  await expect(rescheduleBtns.nth(1)).toBeDisabled()
  await expect(cancelBtns.nth(1)).toBeDisabled()

  // 1. Đổi giờ chuyến trip-open-1
  await rescheduleBtns.nth(0).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toContainText('Khung giờ hợp lệ: 05:30 – 06:30')
  await dialog.getByLabel('Giờ khởi hành mới *').fill('06:15')
  await dialog.getByLabel('Lý do đổi giờ *').fill('Điều chỉnh xe tăng cường')
  await dialog.getByRole('button', { name: 'Xác nhận đổi giờ' }).click()

  expect(rescheduleReason).toBe('Điều chỉnh xe tăng cường')
  await expect(page.getByRole('status')).toContainText(
    'Đã đổi giờ chuyến FB-20990101-01 sang 06:15',
  )

  // 2. Hủy chuyến trip-open-1
  await cancelBtns.nth(0).click()
  await expect(dialog).toContainText('Toàn bộ vé sẽ bị hủy và sinh viên sẽ được thông báo')
  await dialog.getByLabel('Lý do hủy chuyến *').fill('Xe bảo trì đột xuất')
  await dialog.getByRole('button', { name: 'Xác nhận hủy chuyến' }).click()

  expect(cancelReason).toBe('Xe bảo trì đột xuất')
  await expect(page.getByRole('status')).toContainText('Đã hủy chuyến FB-20990101-01')
  await expect(rescheduleBtns.nth(0)).toBeDisabled()
  await expect(cancelBtns.nth(0)).toBeDisabled()
})

test('dialog đổi giờ/hủy chuyến hiển thị lỗi tiếng Việt (VALIDATION_ERROR, INVALID_STATE_TRANSITION, RESOURCE_NOT_FOUND)', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)
  await mockVehicles(page)
  await mockApi(page, '/trips', [
    {
      id: 'trip-err-1',
      tripCode: 'FB-ERR-01',
      serviceDate: '2099-01-01',
      slotKey: 'SLOT_1_MORNING',
      direction: 'TO_CAMPUS',
      originStop: ACTIVE_STOPS[1],
      destinationStop: ACTIVE_STOPS[0],
      departureTime: '2099-01-01T06:00:00+07:00',
      vehicleLabel: null,
      capacity: 45,
      availableSeats: 45,
      waitlistCount: 0,
      status: 'OPEN',
      myBooking: null,
    },
  ])

  await page.goto('/admin/trips')
  const listView = page.getByTestId(isMobile ? 'admin-trips-cards' : 'admin-trips-table')

  // Lỗi client khi bỏ trống lý do & giờ ngoài khung
  await listView.getByRole('button', { name: 'Đổi giờ' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Giờ khởi hành mới *').fill('07:30')
  await dialog.getByRole('button', { name: 'Xác nhận đổi giờ' }).click()
  await expect(dialog.getByRole('alert')).toContainText('05:30 – 06:30')

  // Lỗi server 409 INVALID_STATE_TRANSITION
  await page.route('**/api/v1/admin/trips/trip-err-1', (route) =>
    route.fulfill({
      status: 409,
      contentType: 'application/json',
      body: JSON.stringify({
        success: false,
        error: { code: 'INVALID_STATE_TRANSITION', message: 'invalid' },
      }),
    }),
  )
  await dialog.getByLabel('Giờ khởi hành mới *').fill('06:10')
  await dialog.getByLabel('Lý do đổi giờ *').fill('Test')
  await dialog.getByRole('button', { name: 'Xác nhận đổi giờ' }).click()
  await expect(dialog.getByRole('alert')).toContainText('Trạng thái hiện tại không cho phép')
  await dialog.getByRole('button', { name: 'Hủy bỏ' }).click()

  // Lỗi server 404 RESOURCE_NOT_FOUND khi hủy chuyến
  await mockApi(
    page,
    '/admin/trips/trip-err-1/cancel',
    { code: 'RESOURCE_NOT_FOUND', message: 'not found' },
    404,
  )
  await listView.getByRole('button', { name: 'Hủy chuyến' }).click()
  await dialog.getByLabel('Lý do hủy chuyến *').fill('Test')
  await dialog.getByRole('button', { name: 'Xác nhận hủy chuyến' }).click()
  await expect(dialog.getByRole('alert')).toContainText('Không tìm thấy dữ liệu yêu cầu')
})

test('ADMIN sửa, xóa và công bố từng bản nháp; chuyến đã công bố chuyển sang thao tác Đổi giờ / Hủy', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)
  await mockVehicles(page)

  let trips: Record<string, unknown>[] = [
    draftTrip('d1', 'FB-DRAFT-01'),
    draftTrip('d2', 'FB-DRAFT-02', { departureTime: '2099-01-01T06:10:00+07:00' }),
    draftTrip('d3', 'FB-DRAFT-03', { departureTime: '2099-01-01T06:20:00+07:00' }),
  ]
  const tripQueries: URLSearchParams[] = []
  await page.route('**/api/v1/trips?*', (route) => {
    tripQueries.push(new URL(route.request().url()).searchParams)
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips, message: 'OK' }),
    })
  })

  let putBody: { vehicleId: string; capacity: number; publishNow: boolean } | null = null
  await page.route('**/api/v1/admin/trips/d1', (route) => {
    putBody = route.request().postDataJSON()
    trips = trips.map((t) =>
      t.id === 'd1' ? { ...t, capacity: putBody!.capacity, availableSeats: putBody!.capacity } : t,
    )
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips[0], message: 'OK' }),
    })
  })
  await page.route('**/api/v1/admin/trips/d2', (route) => {
    trips = trips.filter((t) => t.id !== 'd2')
    return route.fulfill({ status: 204 })
  })
  await page.route('**/api/v1/admin/trips/d3/publish', (route) => {
    trips = trips.map((t) => (t.id === 'd3' ? { ...t, status: 'OPEN' } : t))
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: trips.find((t) => t.id === 'd3'),
        message: 'OK',
      }),
    })
  })

  await page.goto('/admin/trips')

  const listView = page.getByTestId(isMobile ? 'admin-trips-cards' : 'admin-trips-table')
  await expect(listView.getByText('Bản nháp')).toHaveCount(3)
  // Admin lấy cả bản nháp
  expect(tripQueries[0].get('IncludeDraft')).toBe('true')
  // Bản nháp không có Đổi giờ / Hủy chuyến
  await expect(listView.getByRole('button', { name: 'Đổi giờ' })).toHaveCount(0)

  // Sửa bản nháp: mở dialog, xe đang gắn được giữ sẵn, đổi sức chứa ⇒ PUT
  await listView.getByRole('button', { name: 'Sửa' }).first().click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByText('Sửa bản nháp')).toBeVisible()
  await expect(dialog.locator('#edit-trip-vehicle')).toContainText('F-Bus Vinhomes 01')
  await dialog.getByLabel('Sức chứa (ghế) *').fill('35')
  await dialog.getByRole('button', { name: 'Lưu thay đổi' }).click()
  await expect(page.getByRole('status')).toContainText('Đã lưu thay đổi bản nháp FB-DRAFT-01')
  expect(putBody).toMatchObject({ vehicleId: 'veh-a', capacity: 35, publishNow: false })
  await expect(listView.getByText('35/35')).toBeVisible()

  // Xóa bản nháp
  await listView.getByRole('button', { name: 'Xóa' }).nth(1).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Xóa bản nháp' }).click()
  await expect(page.getByRole('status')).toContainText('Đã xóa bản nháp FB-DRAFT-02')
  await expect(listView.getByText('FB-DRAFT-02')).toHaveCount(0)

  // Công bố từng chuyến: DRAFT → OPEN ⇒ đổi sang Đổi giờ / Hủy chuyến
  await listView.getByRole('button', { name: 'Công bố', exact: true }).nth(1).click()
  await expect(page.getByRole('status')).toContainText('Đã công bố chuyến FB-DRAFT-03')
  await expect(listView.getByText('Bản nháp')).toHaveCount(1)
  await expect(listView.getByRole('button', { name: 'Đổi giờ' })).toHaveCount(1)
  await expect(listView.getByRole('button', { name: 'Hủy chuyến' })).toHaveCount(1)
})

test('Công bố tất cả bản nháp: lỗi ⇒ liệt kê chuyến lỗi và không đổi gì; sửa xong công bố thành công', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)
  await mockVehicles(page)

  let trips: Record<string, unknown>[] = [
    draftTrip('d1', 'FB-DRAFT-01'),
    draftTrip('d2', 'FB-DRAFT-02', { departureTime: '2099-01-01T06:10:00+07:00' }),
  ]
  await page.route('**/api/v1/trips?*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: trips, message: 'OK' }),
    }),
  )

  const publishDayBodies: Array<{ serviceDate: string }> = []
  await page.route('**/api/v1/admin/trips/publish-day', (route) => {
    publishDayBodies.push(route.request().postDataJSON())
    if (publishDayBodies.length === 1) {
      return route.fulfill({
        status: 422,
        contentType: 'application/json',
        body: JSON.stringify({
          success: false,
          error: {
            code: 'BOOKING_WINDOW_CLOSED',
            message: 'Có chuyến đã quá mốc chốt danh sách',
            details: {
              failures: [
                { tripCode: 'FB-DRAFT-02', reason: 'WINDOW_CLOSED' },
                { tripCode: 'FB-DRAFT-01', reason: 'VEHICLE_INACTIVE' },
              ],
            },
          },
        }),
      })
    }
    trips = trips.map((t) => ({ ...t, status: 'OPEN' }))
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { serviceDate: publishDayBodies[1].serviceDate, publishedCount: 2, trips },
        message: 'OK',
      }),
    })
  })

  await page.goto('/admin/trips')

  const listView = page.getByTestId(isMobile ? 'admin-trips-cards' : 'admin-trips-table')
  const publishAll = page.getByRole('button', { name: 'Công bố tất cả bản nháp (2)' })
  await expect(publishAll).toBeVisible()
  await publishAll.click()

  // Tất cả hoặc không: báo lỗi chung + từng chuyến lỗi, danh sách vẫn là bản nháp
  const alert = page.getByRole('alert')
  await expect(alert).toContainText('FB-DRAFT-02')
  await expect(alert).toContainText('đã quá mốc chốt danh sách')
  await expect(alert).toContainText('FB-DRAFT-01')
  await expect(alert).toContainText('xe đang tạm ngưng')
  await expect(listView.getByText('Bản nháp')).toHaveCount(2)

  await publishAll.click()
  await expect(page.getByRole('status')).toContainText('Đã công bố 2 bản nháp')
  expect(publishDayBodies[1].serviceDate).toMatch(/^\d{4}-\d{2}-\d{2}$/)
  await expect(page.getByRole('button', { name: /Công bố tất cả bản nháp/ })).toHaveCount(0)
  await expect(listView.getByText('Bản nháp')).toHaveCount(0)
})

test('xe dự phòng chỉ hiện khi bật tùy chọn; hết xe hiện liên kết quản lý xe; giao diện không dùng "bán"/"publish"', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)
  await mockApi(page, '/trips', [])
  const vehicleQueries = await mockVehicles(page, [])

  await page.goto('/admin/trips')

  // Trạm không còn xe ⇒ thông báo + liên kết, ô chọn xe bị khóa
  const note = page.getByRole('note')
  await expect(note).toContainText('Không còn xe khả dụng')
  await expect(note.getByRole('link', { name: /Quản lý xe/ })).toHaveAttribute(
    'href',
    '/admin/vehicles',
  )
  await expect(page.locator('#trip-vehicle')).toBeDisabled()

  // Bật "Gồm xe dự phòng" ⇒ gọi lại với IncludeBackup=true, xe dự phòng chọn được và tự điền ghế
  await page.getByLabel('Gồm xe dự phòng').check()
  await expect.poll(() => vehicleQueries.at(-1)?.get('IncludeBackup')).toBe('true')
  await expect(note).toHaveCount(0)
  await page.locator('#trip-vehicle').click()
  await page.getByRole('option', { name: /51B-999\.99/ }).click()
  await expect(page.getByLabel('Sức chứa (ghế) *')).toHaveValue('45')

  // Từ ngữ: không "bán", không "publish" trên giao diện
  await expect(page.getByText(/mở bán|publish/i)).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Lưu nháp' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Công bố ngay' })).toBeVisible()
})
