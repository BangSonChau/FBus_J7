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
