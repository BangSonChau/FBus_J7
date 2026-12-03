import { ERROR_MESSAGES } from '../src/shared/errorMessages'
import { expect, loginAs, mockApi, test } from './fixtures'

interface MockVehicle {
  id: string
  name: string
  licensePlate: string
  color: string
  capacity: number
  assignedStop: { id: string; code: string; name: string } | null
  isBackup: boolean
  isActive: boolean
  fuelConsumptionLitersPer100Km?: number | string | null
  averageSpeedKmh?: number | string | null
  activeTripCount: number
  createdAt: string
  updatedAt: string
}

const STOPS = [
  {
    id: 'stop-campus',
    code: 'FPTU_HCM',
    name: 'Đại học FPT TP.HCM',
    address: 'Khu CNC',
    isCampus: true,
    isActive: true,
    activeTripCount: 0,
  },
  {
    id: 'stop-vh',
    code: 'VINHOMES',
    name: 'Vinhomes Grand Park',
    address: 'Cổng chính',
    isCampus: false,
    isActive: true,
    activeTripCount: 1,
  },
]

test('ADMIN quản lý đội xe: xem danh sách, lọc, thêm xe trạm & xe dự phòng, sửa và tắt xe có chuyến active', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', STOPS)

  let vehicles: MockVehicle[] = [
    {
      id: 'v-1',
      name: 'F-Bus 01',
      licensePlate: '51B-111.11',
      color: 'Cam trắng',
      capacity: 45,
      assignedStop: { id: 'stop-vh', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
      isBackup: false,
      isActive: true,
      activeTripCount: 2,
      createdAt: '2026-12-01T00:00:00Z',
      updatedAt: '2026-12-01T00:00:00Z',
    },
  ]

  await page.route('**/api/v1/admin/vehicles', async (route) => {
    const method = route.request().method()
    if (method === 'GET') {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, data: vehicles, message: 'OK' }),
      })
    }
    if (method === 'POST') {
      const body = route.request().postDataJSON() as {
        name: string
        licensePlate: string
        color: string
        capacity: number
        assignedStopId: string | null
      }
      const stop = body.assignedStopId ? STOPS.find((s) => s.id === body.assignedStopId) : null
      const created: MockVehicle = {
        id: 'v-new',
        name: body.name,
        licensePlate: body.licensePlate,
        color: body.color,
        capacity: body.capacity,
        assignedStop: stop ? { id: stop.id, code: stop.code, name: stop.name } : null,
        isBackup: !stop,
        isActive: true,
        activeTripCount: 0,
        createdAt: '2026-12-03T00:00:00Z',
        updatedAt: '2026-12-03T00:00:00Z',
      }
      vehicles = [created, ...vehicles]
      return route.fulfill({
        status: 201,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, data: created, message: 'OK' }),
      })
    }
    return route.fallback()
  })

  await page.route('**/api/v1/admin/vehicles/*', async (route) => {
    const vehicleId = route.request().url().split('/').pop()!
    const body = route.request().postDataJSON() as Partial<MockVehicle> & {
      assignedStopId?: string | null
    }
    const current = vehicles.find((v) => v.id === vehicleId)!
    const updated: MockVehicle = {
      ...current,
      name: body.name ?? current.name,
      licensePlate: body.licensePlate ?? current.licensePlate,
      color: body.color ?? current.color,
      capacity: body.capacity ?? current.capacity,
      isActive: body.isActive ?? current.isActive,
    }
    vehicles = vehicles.map((v) => (v.id === vehicleId ? updated : v))
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: updated, message: 'OK' }),
    })
  })

  await page.goto('/admin/vehicles')

  const listView = page.getByTestId(isMobile ? 'vehicles-cards' : 'vehicles-table')
  await expect(listView.getByText('51B-111.11')).toBeVisible()

  // 1. Thêm xe dự phòng mới
  await page.getByRole('button', { name: 'Thêm xe' }).click()
  await page.getByLabel('Tên xe *').fill('F-Bus Dự Phòng')
  await page.getByLabel('Biển số *').fill(' 51b-999.99 ')
  await page.getByLabel('Màu xe *').fill('Trắng')
  await page.getByLabel('Sức chứa (ghế) *').fill('30')
  await page.getByRole('button', { name: 'Thêm xe' }).last().click()

  await expect(listView.getByText('51B-999.99')).toBeVisible()
  await expect(listView.getByText('Dự phòng', { exact: true })).toBeVisible()

  // 2. Lọc theo Xe dự phòng
  await page.getByRole('combobox', { name: 'Lọc theo trạm' }).click()
  await page.getByRole('option', { name: 'Xe dự phòng' }).click()
  await expect(listView.getByText('51B-999.99')).toBeVisible()
  await expect(listView.getByText('51B-111.11')).toHaveCount(0)

  // Đặt lại bộ lọc trạm
  await page.getByRole('combobox', { name: 'Lọc theo trạm' }).click()
  await page.getByRole('option', { name: 'Tất cả trạm' }).click()

  // 3. Tắt xe có activeTripCount = 2 ⇒ hiện cảnh báo + nút sang /admin/trips
  const row = isMobile
    ? listView.getByTestId('vehicle-card').filter({ hasText: '51B-111.11' })
    : listView.locator('tr', { hasText: '51B-111.11' })
  await row.getByRole('button', { name: 'Tắt' }).click()

  await expect(page.getByRole('alert')).toContainText('51B-111.11')
  await expect(page.getByRole('alert')).toContainText('2 chuyến chưa kết thúc')
  await expect(page.getByRole('link', { name: 'Đi tới Quản lý chuyến' })).toHaveAttribute(
    'href',
    '/admin/trips',
  )
})

test('hiển thị lỗi tiếng Việt cho VALIDATION_ERROR, INVALID_STATE_TRANSITION và STUDENT bị chặn 403', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', STOPS)
  await mockApi(page, '/admin/vehicles', [
    {
      id: 'v-1',
      name: 'F-Bus 01',
      licensePlate: '51B-111.11',
      color: 'Cam',
      capacity: 45,
      assignedStop: null,
      isBackup: true,
      isActive: true,
      activeTripCount: 1,
      createdAt: '2026-12-01T00:00:00Z',
      updatedAt: '2026-12-01T00:00:00Z',
    },
  ])
  await mockApi(
    page,
    '/admin/vehicles/v-1',
    { code: 'INVALID_STATE_TRANSITION', message: 'locked' },
    409,
  )

  await page.goto('/admin/vehicles')
  const listView = page.getByTestId(isMobile ? 'vehicles-cards' : 'vehicles-table')
  await listView.getByRole('button', { name: 'Sửa' }).click()
  await page.getByRole('button', { name: 'Lưu thay đổi' }).click()
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText(
    ERROR_MESSAGES.INVALID_STATE_TRANSITION,
  )

  await loginAs(page, 'STUDENT')
  await page.goto('/admin/vehicles')
  await expect(page.getByText('403 · FORBIDDEN_ROLE')).toBeVisible()
})

interface VehicleBody {
  name?: string
  licensePlate?: string
  color?: string
  capacity?: number
  assignedStopId?: string | null
  fuelConsumptionLitersPer100Km?: number | null
  averageSpeedKmh?: number | null
}

const SPEC_VEHICLES: MockVehicle[] = [
  {
    id: 'v-spec',
    name: 'F-Bus Có Thông Số',
    licensePlate: '51B-222.22',
    color: 'Cam',
    capacity: 45,
    assignedStop: null,
    isBackup: true,
    isActive: true,
    // Máy chủ trả decimal dạng số hoặc chuỗi (schema `number | string`).
    fuelConsumptionLitersPer100Km: '22.5',
    averageSpeedKmh: 30,
    activeTripCount: 0,
    createdAt: '2026-12-01T00:00:00Z',
    updatedAt: '2026-12-01T00:00:00Z',
  },
  {
    id: 'v-legacy',
    name: 'F-Bus Cũ',
    licensePlate: '51B-333.33',
    color: 'Trắng',
    capacity: 30,
    assignedStop: null,
    isBackup: true,
    isActive: true,
    fuelConsumptionLitersPer100Km: null,
    averageSpeedKmh: null,
    activeTripCount: 0,
    createdAt: '2026-12-01T00:00:00Z',
    updatedAt: '2026-12-01T00:00:00Z',
  },
]

test('ADMIN nhập mức tiêu hao và vận tốc: gửi đúng body, để trống gửi null, giá trị sai bị chặn, form sửa điền sẵn', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', STOPS)

  let vehicles = SPEC_VEHICLES
  const postBodies: VehicleBody[] = []
  const patchBodies: Array<{ id: string; body: VehicleBody }> = []

  await page.route('**/api/v1/admin/vehicles', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as VehicleBody
      postBodies.push(body)
      const created: MockVehicle = {
        id: `v-new-${postBodies.length}`,
        name: body.name ?? '',
        licensePlate: body.licensePlate ?? '',
        color: body.color ?? '',
        capacity: body.capacity ?? 0,
        assignedStop: null,
        isBackup: true,
        isActive: true,
        fuelConsumptionLitersPer100Km: body.fuelConsumptionLitersPer100Km,
        averageSpeedKmh: body.averageSpeedKmh,
        activeTripCount: 0,
        createdAt: '2026-12-03T00:00:00Z',
        updatedAt: '2026-12-03T00:00:00Z',
      }
      vehicles = [created, ...vehicles]
      return route.fulfill({
        status: 201,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, data: created, message: 'OK' }),
      })
    }
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: vehicles, message: 'OK' }),
    })
  })

  await page.route('**/api/v1/admin/vehicles/*', async (route) => {
    const id = route.request().url().split('/').pop()!
    const body = route.request().postDataJSON() as VehicleBody
    patchBodies.push({ id, body })
    const current = vehicles.find((v) => v.id === id)!
    const updated: MockVehicle = {
      ...current,
      fuelConsumptionLitersPer100Km: body.fuelConsumptionLitersPer100Km,
      averageSpeedKmh: body.averageSpeedKmh,
    }
    vehicles = vehicles.map((v) => (v.id === id ? updated : v))
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: updated, message: 'OK' }),
    })
  })

  await page.goto('/admin/vehicles')
  const listView = page.getByTestId(isMobile ? 'vehicles-cards' : 'vehicles-table')
  const rowOf = (plate: string) =>
    isMobile
      ? listView.getByTestId('vehicle-card').filter({ hasText: plate })
      : listView.locator('tr', { hasText: plate })

  // 1. Danh sách: xe có thông số hiện số liệu (chuỗi "22.5" vẫn hiển thị gọn), xe cũ ghi chú không tham gia gợi ý
  await expect(rowOf('51B-222.22').getByTestId('vehicle-spec')).toHaveText(
    '22.5 lít/100 km · 30 km/h',
  )
  await expect(rowOf('51B-333.33').getByTestId('vehicle-spec')).toHaveText(
    'Chưa khai báo thông số, không tham gia gợi ý',
  )

  // 2. Thêm xe: giá trị sai bị chặn trước khi gọi API
  await page.getByRole('button', { name: 'Thêm xe' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Tên xe *').fill('F-Bus Mới')
  await dialog.getByLabel('Biển số *').fill('51b-444.44')
  await dialog.getByLabel('Màu xe *').fill('Xanh')
  await dialog.getByLabel('Sức chứa (ghế) *').fill('16')

  const fuel = dialog.getByLabel('Mức tiêu hao (lít/100 km)')
  const speed = dialog.getByLabel('Vận tốc trung bình (km/h)')
  const submit = dialog.getByRole('button', { name: 'Thêm xe' })

  for (const [value, message] of [
    ['0', 'Mức tiêu hao phải lớn hơn 0'],
    ['-5', 'Mức tiêu hao phải lớn hơn 0'],
    ['100.5', 'không vượt quá 100 lít/100 km'],
  ] as const) {
    await fuel.fill(value)
    await submit.click()
    await expect(dialog.getByRole('alert')).toContainText(message)
  }
  await fuel.fill('12.5')
  for (const [value, message] of [
    ['0', 'Vận tốc trung bình phải lớn hơn 0'],
    ['150.5', 'không vượt quá 150 km/h'],
  ] as const) {
    await speed.fill(value)
    await submit.click()
    await expect(dialog.getByRole('alert')).toContainText(message)
  }
  expect(postBodies).toHaveLength(0)

  // 3. Nhập đúng ⇒ gửi số
  await speed.fill('28')
  await submit.click()
  await expect(rowOf('51B-444.44').getByTestId('vehicle-spec')).toHaveText(
    '12.5 lít/100 km · 28 km/h',
  )
  expect(postBodies).toHaveLength(1)
  expect(postBodies[0]).toMatchObject({
    name: 'F-Bus Mới',
    licensePlate: '51B-444.44',
    capacity: 16,
    fuelConsumptionLitersPer100Km: 12.5,
    averageSpeedKmh: 28,
  })

  // 4. Để trống cả hai ⇒ gửi null (chưa khai báo)
  await page.getByRole('button', { name: 'Thêm xe' }).click()
  await dialog.getByLabel('Tên xe *').fill('F-Bus Trống')
  await dialog.getByLabel('Biển số *').fill('51B-555.55')
  await dialog.getByLabel('Màu xe *').fill('Đỏ')
  await submit.click()
  await expect(rowOf('51B-555.55').getByTestId('vehicle-spec')).toHaveText(
    'Chưa khai báo thông số, không tham gia gợi ý',
  )
  expect(postBodies[1].fuelConsumptionLitersPer100Km).toBeNull()
  expect(postBodies[1].averageSpeedKmh).toBeNull()

  // 5. Sửa xe có thông số: form điền sẵn, xóa một ô ⇒ gửi null cho ô đó và giữ ô kia
  await rowOf('51B-222.22').getByRole('button', { name: 'Sửa' }).click()
  await expect(fuel).toHaveValue('22.5')
  await expect(speed).toHaveValue('30')
  await fuel.fill('')
  await dialog.getByRole('button', { name: 'Lưu thay đổi' }).click()
  await expect(rowOf('51B-222.22').getByTestId('vehicle-spec')).toHaveText(
    'Chưa khai báo thông số, không tham gia gợi ý',
  )
  expect(patchBodies).toHaveLength(1)
  expect(patchBodies[0].id).toBe('v-spec')
  expect(patchBodies[0].body.fuelConsumptionLitersPer100Km).toBeNull()
  expect(patchBodies[0].body.averageSpeedKmh).toBe(30)

  // 6. Sửa xe cũ: hai ô trống sẵn
  await rowOf('51B-333.33').getByRole('button', { name: 'Sửa' }).click()
  await expect(fuel).toHaveValue('')
  await expect(speed).toHaveValue('')
})

test('máy chủ trả VALIDATION_ERROR khi lưu thông số xe ⇒ hiện lỗi tiếng Việt trong hộp thoại', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', STOPS)
  await mockApi(page, '/admin/vehicles', SPEC_VEHICLES)
  await mockApi(
    page,
    '/admin/vehicles/v-spec',
    { code: 'VALIDATION_ERROR', message: 'invalid' },
    400,
  )

  await page.goto('/admin/vehicles')
  const listView = page.getByTestId(isMobile ? 'vehicles-cards' : 'vehicles-table')
  const row = isMobile
    ? listView.getByTestId('vehicle-card').filter({ hasText: '51B-222.22' })
    : listView.locator('tr', { hasText: '51B-222.22' })
  await row.getByRole('button', { name: 'Sửa' }).click()
  await page.getByRole('button', { name: 'Lưu thay đổi' }).click()

  await expect(page.getByRole('dialog').getByRole('alert')).toContainText(
    ERROR_MESSAGES.VALIDATION_ERROR,
  )
})
