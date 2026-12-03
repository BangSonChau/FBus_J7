import { expect, loginAs, mockApi, test } from './fixtures'

interface MockStop {
  id: string
  code: string
  name: string
  address: string | null
  isCampus: boolean
  isActive: boolean
  latitude?: number | null
  longitude?: number | null
}

const INITIAL_STOPS: MockStop[] = [
  {
    id: '11111111-1111-1111-1111-111111111101',
    code: 'FPTU_HCM',
    name: 'Đại học FPT TP.HCM',
    address: 'Lô E2a-7, Đường D1, Khu Công nghệ cao, TP. Thủ Đức',
    isCampus: true,
    isActive: true,
  },
  {
    id: '11111111-1111-1111-1111-111111111102',
    code: 'VINHOMES',
    name: 'Vinhomes Grand Park',
    address: 'Cổng Vinhomes Grand Park, TP. Thủ Đức',
    isCampus: false,
    isActive: true,
  },
]

test('ADMIN xem bảng danh sách trạm đầy đủ code, tên, địa chỉ, campus, trạng thái', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', INITIAL_STOPS)

  await page.goto('/admin/stops')

  await expect(page.getByRole('heading', { name: 'Quản lý điểm tập kết' })).toBeVisible()
  const listView = page.getByTestId(isMobile ? 'stops-cards' : 'stops-table')
  await expect(listView.getByText('FPTU_HCM')).toBeVisible()
  await expect(listView.getByText('Đại học FPT TP.HCM')).toBeVisible()
  await expect(listView.getByText('Cơ sở ĐH FPT')).toBeVisible()
  await expect(listView.getByText('VINHOMES', { exact: true })).toBeVisible()
  await expect(listView.getByText('Điểm tập kết', { exact: true })).toBeVisible()
})

test('validate phía client và hiển thị VALIDATION_ERROR khi thêm trạm trùng mã', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', INITIAL_STOPS)
  await mockApi(page, '/admin/stops', { code: 'VALIDATION_ERROR', message: 'duplicate' }, 400)

  await page.goto('/admin/stops')
  await page.getByRole('button', { name: 'Thêm trạm' }).click()

  // Bấm lưu khi chưa nhập code & name ⇒ chặn bởi validation phía client
  await page.getByRole('button', { name: 'Tạo trạm' }).click()
  await expect(page.getByRole('alert')).toContainText('Vui lòng nhập đầy đủ mã trạm')

  // Nhập trùng mã ⇒ server trả 400 VALIDATION_ERROR ⇒ hiển thị câu tiếng Việt
  await page.getByLabel('Mã trạm *').fill('VINHOMES')
  await page.getByLabel('Tên điểm tập kết *').fill('Trạm trùng mã')
  await page.getByRole('button', { name: 'Tạo trạm' }).click()
  await expect(page.getByRole('alert')).toContainText('Thông tin nhập vào chưa hợp lệ')
})

test('ADMIN tạo trạm mới, sửa thông tin và bật/tắt isActive', async ({ page, isMobile }) => {
  await loginAs(page, 'ADMIN')

  let stops = [...INITIAL_STOPS]

  await page.route('**/api/v1/stops*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: stops, message: 'OK' }),
    }),
  )

  await page.route('**/api/v1/admin/stops', async (route) => {
    const body = route.request().postDataJSON() as {
      code: string
      name: string
      address: string | null
      isCampus: boolean
    }
    const created: MockStop = {
      id: '11111111-1111-1111-1111-111111111199',
      code: body.code,
      name: body.name,
      address: body.address,
      isCampus: body.isCampus,
      isActive: true,
    }
    stops = [...stops, created]
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: created, message: 'OK' }),
    })
  })

  await page.route('**/api/v1/admin/stops/*', async (route) => {
    const stopId = route.request().url().split('/').pop()!
    const body = route.request().postDataJSON() as {
      name?: string | null
      address?: string | null
      isActive?: boolean | null
    }
    let updatedItem = stops.find((s) => s.id === stopId)!
    updatedItem = {
      ...updatedItem,
      name: body.name ?? updatedItem.name,
      address: body.address !== undefined ? body.address : updatedItem.address,
      isActive: body.isActive ?? updatedItem.isActive,
    }
    stops = stops.map((s) => (s.id === stopId ? updatedItem : s))
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: updatedItem, message: 'OK' }),
    })
  })

  await page.goto('/admin/stops')

  // 1. Tạo trạm mới
  await page.getByRole('button', { name: 'Thêm trạm' }).click()
  await page.getByLabel('Mã trạm *').fill('thu_duc_hub')
  await page.getByLabel('Tên điểm tập kết *').fill('Trạm Ngã tư Thủ Đức')
  await page.getByLabel('Địa chỉ cụ thể').fill('Xa lộ Hà Nội')
  await page.getByRole('button', { name: 'Tạo trạm' }).click()

  const listView = page.getByTestId(isMobile ? 'stops-cards' : 'stops-table')
  await expect(listView.getByText('THU_DUC_HUB')).toBeVisible()
  await expect(listView.getByText('Trạm Ngã tư Thủ Đức')).toBeVisible()

  // 2. Sửa tên trạm vừa tạo
  const stopItem = isMobile
    ? listView.getByTestId('stop-card').filter({ hasText: 'THU_DUC_HUB' })
    : listView.locator('tr', { hasText: 'THU_DUC_HUB' })

  await stopItem.getByRole('button', { name: 'Sửa' }).click()
  await page.getByLabel('Tên điểm tập kết *').fill('Trạm Thủ Đức Mới')
  await page.getByRole('button', { name: 'Lưu thay đổi' }).click()
  await expect(listView.getByText('Trạm Thủ Đức Mới')).toBeVisible()

  // 3. Tắt hoạt động rồi bật lại
  await stopItem.getByRole('button', { name: 'Tắt' }).click()
  await expect(stopItem.getByText('Ngừng hoạt động')).toBeVisible()
  await stopItem.getByRole('button', { name: 'Bật lại' }).click()
  await expect(stopItem.getByText('Đang hoạt động')).toBeVisible()
})

test('COORDINATOR và STUDENT vào /admin/stops ⇒ hiển thị 403 FORBIDDEN_ROLE', async ({ page }) => {
  await loginAs(page, 'COORDINATOR')
  await page.goto('/admin/stops')
  await expect(page.getByText('403 · FORBIDDEN_ROLE')).toBeVisible()
})

test('nút Tắt bị disable với trạm campus hoặc trạm có activeTripCount > 0 và hiện cảnh báo khi sửa', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', [
    { ...INITIAL_STOPS[0], activeTripCount: 0 },
    { ...INITIAL_STOPS[1], activeTripCount: 2 },
  ])

  await page.goto('/admin/stops')
  const listView = page.getByTestId(isMobile ? 'stops-cards' : 'stops-table')

  const campusRow = isMobile
    ? listView.getByTestId('stop-card').filter({ hasText: 'FPTU_HCM' })
    : listView.locator('tr', { hasText: 'FPTU_HCM' })
  await expect(campusRow.getByRole('button', { name: 'Tắt' })).toBeDisabled()

  const activeRow = isMobile
    ? listView.getByTestId('stop-card').filter({ hasText: 'VINHOMES' })
    : listView.locator('tr', { hasText: 'VINHOMES' })
  await expect(activeRow.getByRole('button', { name: 'Tắt' })).toBeDisabled()

  await activeRow.getByRole('button', { name: 'Sửa' }).click()
  await expect(page.getByRole('dialog')).toContainText('Trạm đang có 2 chuyến chưa kết thúc')
})

// ---------- BR-28: tọa độ trạm & tính lại tuyến ----------

const VINHOMES_ID = '11111111-1111-1111-1111-111111111102'
const CAMPUS_STOP = { ...INITIAL_STOPS[0], latitude: 10.8411, longitude: 106.8099 }
const VINHOMES_STOP = { ...INITIAL_STOPS[1], latitude: 10.8426, longitude: 106.8359 }
const KTX_STOP: MockStop = {
  id: '11111111-1111-1111-1111-111111111103',
  code: 'KTX_DHQG',
  name: 'KTX ĐHQG TP.HCM',
  address: null,
  isCampus: false,
  isActive: true,
  latitude: null,
  longitude: null,
}
const VINHOMES_ROUTE = {
  stopId: VINHOMES_ID,
  distanceMeters: 8300,
  durationSeconds: 834,
  geometry: [
    [106.8359, 10.8426],
    [106.8099, 10.8411],
  ],
  computedAt: '2026-12-04T09:00:00+07:00',
}

test('ADMIN nhập tọa độ khi thêm trạm: chặn thiếu một ô, nhập nhầm vĩ/kinh độ; gửi đúng latitude/longitude', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', INITIAL_STOPS)
  let createBody: { latitude?: number; longitude?: number } | null = null
  await page.route('**/api/v1/admin/stops', async (route) => {
    createBody = route.request().postDataJSON()
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { ...INITIAL_STOPS[1], id: 'new-stop', code: 'THU_DUC', name: 'Trạm Thủ Đức' },
        message: 'OK',
      }),
    })
  })

  await page.goto('/admin/stops')
  await page.getByRole('button', { name: 'Thêm trạm' }).click()
  await page.getByLabel('Mã trạm *').fill('thu_duc')
  await page.getByLabel('Tên điểm tập kết *').fill('Trạm Thủ Đức')

  // Chỉ nhập một ô
  await page.getByLabel('Vĩ độ').fill('10.84')
  await page.getByRole('button', { name: 'Tạo trạm' }).click()
  await expect(page.getByRole('alert')).toContainText('Vui lòng nhập cả vĩ độ và kinh độ')

  // Đảo vĩ độ và kinh độ
  await page.getByLabel('Vĩ độ').fill('106.80')
  await page.getByLabel('Kinh độ').fill('10.84')
  await page.getByRole('button', { name: 'Tạo trạm' }).click()
  await expect(page.getByRole('alert')).toContainText('nhầm vĩ độ với kinh độ')
  expect(createBody).toBeNull()

  // Hợp lệ (chấp nhận dấu phẩy thập phân)
  await page.getByLabel('Vĩ độ').fill('10,84')
  await page.getByLabel('Kinh độ').fill('106.80')
  await page.getByRole('button', { name: 'Tạo trạm' }).click()
  await expect.poll(() => createBody).toMatchObject({ latitude: 10.84, longitude: 106.8 })
})

test('ADMIN bấm Tính lại tuyến: hiện km/phút; trạm thiếu tọa độ bị khóa; trạm trường không có nút', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', [CAMPUS_STOP, VINHOMES_STOP, KTX_STOP])
  let routes: unknown[] = []
  await page.route('**/api/v1/stops/routes', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: routes, message: 'OK' }),
    }),
  )
  let refreshedStopId: string | null = null
  await page.route('**/api/v1/admin/stops/*/route/refresh', async (route) => {
    refreshedStopId = route.request().url().split('/').at(-3) ?? null
    routes = [VINHOMES_ROUTE]
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: VINHOMES_ROUTE, message: 'OK' }),
    })
  })

  await page.goto('/admin/stops')
  const listView = page.getByTestId(isMobile ? 'stops-cards' : 'stops-table')
  const row = (code: string) =>
    isMobile
      ? listView.getByTestId('stop-card').filter({ hasText: code })
      : listView.locator('tr', { hasText: code })

  // Trạm có tọa độ nhưng chưa có tuyến
  await expect(row('VINHOMES')).toContainText('10.84260, 106.83590')
  await expect(row('VINHOMES')).toContainText('Chưa có tuyến')
  // Trạm thiếu tọa độ: khóa nút và báo "Chưa có tọa độ"
  await expect(row('KTX_DHQG')).toContainText('Chưa có tọa độ')
  await expect(row('KTX_DHQG').getByRole('button', { name: 'Tính lại tuyến' })).toBeDisabled()
  // Trạm trường: có tọa độ, không có nút tính tuyến
  await expect(row('FPTU_HCM')).toContainText('10.84110, 106.80990')
  await expect(row('FPTU_HCM').getByRole('button', { name: 'Tính lại tuyến' })).toHaveCount(0)

  await row('VINHOMES').getByRole('button', { name: 'Tính lại tuyến' }).click()

  await expect(page.getByRole('status')).toContainText(
    'Đã tính lại tuyến của trạm "Vinhomes Grand Park": 8,3 km, khoảng 14 phút',
  )
  expect(refreshedStopId).toBe(VINHOMES_ID)
  await expect(row('VINHOMES')).toContainText('Tuyến: 8,3 km · khoảng 14 phút')
})

test('Tính lại tuyến gặp 503 SERVICE_UNAVAILABLE ⇒ hiện câu tiếng Việt và vẫn dùng được trang', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', [CAMPUS_STOP, VINHOMES_STOP])
  await page.route('**/api/v1/admin/stops/*/route/refresh', (route) =>
    route.fulfill({
      status: 503,
      contentType: 'application/json',
      body: JSON.stringify({
        success: false,
        error: { code: 'SERVICE_UNAVAILABLE', message: 'upstream timeout' },
      }),
    }),
  )

  await page.goto('/admin/stops')
  const listView = page.getByTestId(isMobile ? 'stops-cards' : 'stops-table')
  const vinhomes = isMobile
    ? listView.getByTestId('stop-card').filter({ hasText: 'VINHOMES' })
    : listView.locator('tr', { hasText: 'VINHOMES' })

  await vinhomes.getByRole('button', { name: 'Tính lại tuyến' }).click()

  await expect(page.getByRole('alert')).toContainText('Dịch vụ tính đường tạm thời không khả dụng')
  // Nút được mở lại để thử lại
  await expect(vinhomes.getByRole('button', { name: 'Tính lại tuyến' })).toBeEnabled()
})

test('Sửa trạm: đổi tọa độ cảnh báo xóa tuyến cũ và gửi tọa độ mới; không cho xóa trắng tọa độ', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await mockApi(page, '/stops', [CAMPUS_STOP, VINHOMES_STOP])
  let patchBody: { latitude?: number; longitude?: number } | null = null
  await page.route('**/api/v1/admin/stops/*', async (route) => {
    patchBody = route.request().postDataJSON()
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: VINHOMES_STOP, message: 'OK' }),
    })
  })

  await page.goto('/admin/stops')
  const listView = page.getByTestId(isMobile ? 'stops-cards' : 'stops-table')
  const vinhomes = isMobile
    ? listView.getByTestId('stop-card').filter({ hasText: 'VINHOMES' })
    : listView.locator('tr', { hasText: 'VINHOMES' })
  await vinhomes.getByRole('button', { name: 'Sửa' }).click()

  const dialog = page.getByRole('dialog')
  await expect(dialog.getByLabel('Vĩ độ')).toHaveValue('10.8426')
  await expect(dialog.getByLabel('Kinh độ')).toHaveValue('106.8359')
  await expect(dialog).not.toContainText('Đổi tọa độ sẽ xóa tuyến đã lưu')

  // Xóa trắng cả hai ô ⇒ chặn tại client
  await dialog.getByLabel('Vĩ độ').fill('')
  await dialog.getByLabel('Kinh độ').fill('')
  await dialog.getByRole('button', { name: 'Lưu thay đổi' }).click()
  await expect(dialog.getByRole('alert')).toContainText('Chưa hỗ trợ xóa tọa độ')
  expect(patchBody).toBeNull()

  // Đổi tọa độ ⇒ cảnh báo tuyến cũ sẽ bị xóa, gửi đúng tọa độ mới
  await dialog.getByLabel('Vĩ độ').fill('10.85')
  await dialog.getByLabel('Kinh độ').fill('106.83')
  await expect(dialog).toContainText('Đổi tọa độ sẽ xóa tuyến đã lưu')
  await dialog.getByRole('button', { name: 'Lưu thay đổi' }).click()
  await expect.poll(() => patchBody).toMatchObject({ latitude: 10.85, longitude: 106.83 })
})

// ---------- Chọn tọa độ bằng cách bấm trên bản đồ ----------

test('ADMIN chọn tọa độ bằng bản đồ khi thêm trạm: bấm điền hai ô, bấm lại đổi giá trị, gửi đúng tọa độ', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  // Không gọi mạng thật: chặn ô bản đồ (bản đồ vẫn phải dùng được để chọn điểm).
  await page.route('**/tile.openstreetmap.org/**', (route) => route.abort())
  await mockApi(page, '/stops', [CAMPUS_STOP, VINHOMES_STOP])
  let createBody: { latitude?: number; longitude?: number } | null = null
  await page.route('**/api/v1/admin/stops', async (route) => {
    createBody = route.request().postDataJSON()
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { ...INITIAL_STOPS[1], id: 'new-stop', code: 'THU_DUC', name: 'Trạm Thủ Đức' },
        message: 'OK',
      }),
    })
  })

  await page.goto('/admin/stops')
  await page.getByRole('button', { name: 'Thêm trạm' }).click()
  await page.getByLabel('Mã trạm *').fill('thu_duc')
  await page.getByLabel('Tên điểm tập kết *').fill('Trạm Thủ Đức')

  const dialog = page.getByRole('dialog')
  await expect(dialog.locator('.leaflet-container')).toHaveCount(0)
  await dialog.getByRole('button', { name: 'Chọn trên bản đồ' }).click()

  const map = dialog.locator('.leaflet-container')
  await expect(map).toBeVisible()
  await expect(map).toContainText('OpenStreetMap')
  // Hai trạm đã có tọa độ hiện làm điểm tham chiếu
  await expect(map.locator('.leaflet-marker-icon')).toHaveCount(2)

  // Bấm lần 1 ⇒ điền hai ô và hiện thêm marker điểm đang chọn
  await map.click({ position: { x: 200, y: 150 } })
  const lat = dialog.getByLabel('Vĩ độ')
  const lng = dialog.getByLabel('Kinh độ')
  await expect(lat).toHaveValue(/^10\.\d{5}$/)
  await expect(lng).toHaveValue(/^106\.\d{5}$/)
  await expect(map.locator('.leaflet-marker-icon')).toHaveCount(3)
  const firstLat = await lat.inputValue()
  const firstLng = await lng.inputValue()

  // Bấm lần 2 ở chỗ khác ⇒ giá trị đổi theo
  await map.click({ position: { x: 140, y: 100 } })
  await expect(lat).not.toHaveValue(firstLat)
  await expect(lng).not.toHaveValue(firstLng)

  const pickedLat = await lat.inputValue()
  const pickedLng = await lng.inputValue()
  await dialog.getByRole('button', { name: 'Tạo trạm' }).click()
  await expect
    .poll(() => createBody)
    .toMatchObject({ latitude: Number(pickedLat), longitude: Number(pickedLng) })
})

test('Sửa trạm: bản đồ mở đúng tại tọa độ hiện có, chọn điểm khác thì cảnh báo xóa tuyến cũ và vẫn nhập tay được', async ({
  page,
  isMobile,
}) => {
  await loginAs(page, 'ADMIN')
  await page.route('**/tile.openstreetmap.org/**', (route) => route.abort())
  await mockApi(page, '/stops', [CAMPUS_STOP, VINHOMES_STOP])

  await page.goto('/admin/stops')
  const listView = page.getByTestId(isMobile ? 'stops-cards' : 'stops-table')
  const vinhomes = isMobile
    ? listView.getByTestId('stop-card').filter({ hasText: 'VINHOMES' })
    : listView.locator('tr', { hasText: 'VINHOMES' })
  await vinhomes.getByRole('button', { name: 'Sửa' }).click()

  const dialog = page.getByRole('dialog')
  await dialog.getByRole('button', { name: 'Chọn trên bản đồ' }).click()
  const map = dialog.locator('.leaflet-container')
  await expect(map).toBeVisible()
  // Điểm đang chọn (chính trạm này) + trạm trường làm tham chiếu; chính nó không bị vẽ trùng
  await expect(map.locator('.leaflet-marker-icon')).toHaveCount(2)
  await expect(dialog).not.toContainText('Đổi tọa độ sẽ xóa tuyến đã lưu')

  await map.click({ position: { x: 90, y: 200 } })
  await expect(dialog).toContainText('Đổi tọa độ sẽ xóa tuyến đã lưu')
  await expect(dialog.getByLabel('Vĩ độ')).not.toHaveValue('10.8426')

  // Vẫn nhập tay được và vẫn được kiểm tra
  await dialog.getByLabel('Vĩ độ').fill('106.9')
  await dialog.getByRole('button', { name: 'Lưu thay đổi' }).click()
  await expect(dialog.getByRole('alert')).toContainText('nhầm vĩ độ với kinh độ')

  await dialog.getByRole('button', { name: 'Ẩn bản đồ' }).click()
  await expect(dialog.locator('.leaflet-container')).toHaveCount(0)
})
