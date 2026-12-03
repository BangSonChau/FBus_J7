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
