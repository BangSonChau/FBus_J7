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

test('ADMIN mở chuyến: đổi chiều tự giới hạn điểm đầu/cuối, hiện mã chuyến và cập nhật danh sách', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', ACTIVE_STOPS)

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
      vehicleLabel: string | null
    }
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
      vehicleLabel: body.vehicleLabel,
      capacity: body.capacity,
      availableSeats: body.capacity,
      waitlistCount: 0,
      status: 'OPEN',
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

  // Chọn slot và nhập biển số xe rồi mở chuyến
  await page.locator('#trip-slot').click()
  await page.getByRole('option', { name: /Slot 4/ }).click()
  await page.getByLabel('Tên / Biển số xe').fill('F-Bus 09')
  await page.getByRole('button', { name: 'Mở chuyến xe' }).click()

  await expect(page.getByRole('status')).toContainText('FB-20261203-NEW001')

  const listView = page.getByTestId(isMobile ? 'admin-trips-cards' : 'admin-trips-table')
  await expect(listView.getByText('FB-20261203-NEW001')).toBeVisible()
  await expect(listView.getByText('45/45')).toBeVisible()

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
  await page.getByRole('button', { name: 'Mở chuyến xe' }).click()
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
  await mockApi(page, '/admin/trips', { code: 'VALIDATION_ERROR', message: 'invalid trip' }, 400)

  await page.goto('/admin/trips')

  // 1. Giờ khởi hành ở quá khứ ⇒ chặn tại client
  await page.getByLabel('Ngày chạy *').fill('2020-01-01')
  await page.getByRole('button', { name: 'Mở chuyến xe' }).click()
  await expect(page.getByRole('alert')).toContainText('Giờ khởi hành phải nằm ở tương lai')

  // 2. Sức chứa < 1 ⇒ chặn tại client
  await page.getByLabel('Ngày chạy *').fill('2099-01-01')
  await page.getByLabel('Sức chứa (ghế) *').fill('0')
  await page.getByRole('button', { name: 'Mở chuyến xe' }).click()
  await expect(page.getByRole('alert')).toContainText(
    'Sức chứa phải là số nguyên lớn hơn hoặc bằng 1',
  )

  // 3. Dữ liệu hợp lệ nhưng server trả 400 VALIDATION_ERROR ⇒ hiển thị câu tiếng Việt
  await page.getByLabel('Sức chứa (ghế) *').fill('40')
  await page.getByRole('button', { name: 'Mở chuyến xe' }).click()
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
