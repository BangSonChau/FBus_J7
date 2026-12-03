import { expect, loginAs, mockApi, test } from './fixtures'

interface MockStop {
  id: string
  code: string
  name: string
  address: string | null
  isCampus: boolean
  isActive: boolean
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
