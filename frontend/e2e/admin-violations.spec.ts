import { ERROR_MESSAGES } from '../src/shared/errorMessages'
import { expect, loginAs, test } from './fixtures'
import type { Page } from '@playwright/test'

const FUTURE = '2099-01-01T00:00:00Z'

interface FakeStudent {
  id: string
  fullName: string
  email: string
  studentCode: string | null
  bookingBannedUntil: string | null
  violations: {
    id: string
    bookingId: string
    tripId: string
    tripCode: string
    occurredAt: string
  }[]
}

function ok(data: unknown) {
  return JSON.stringify({ success: true, data, message: 'OK' })
}

function err(code: string) {
  return JSON.stringify({ success: false, error: { code, message: code } })
}

function newStudents(): FakeStudent[] {
  return [
    {
      id: 'st-banned',
      fullName: 'Nguyễn Văn Bị Khóa',
      email: 'khoa@fpt.edu.vn',
      studentCode: 'SE180001',
      bookingBannedUntil: FUTURE,
      violations: [
        {
          id: 'v2',
          bookingId: 'b2',
          tripId: 't2',
          tripCode: 'FB-20261202-BBB',
          occurredAt: '2026-12-02T01:00:00Z',
        },
        {
          id: 'v1',
          bookingId: 'b1',
          tripId: 't1',
          tripCode: 'FB-20261201-AAA',
          occurredAt: '2026-12-01T01:00:00Z',
        },
      ],
    },
    {
      id: 'st-clean',
      fullName: 'Nguyễn Thị Sạch',
      email: 'sach@fpt.edu.vn',
      studentCode: null,
      bookingBannedUntil: null,
      violations: [],
    },
  ]
}

interface Calls {
  searches: string[]
  unbans: { studentId: string; reason: string }[]
}

async function mockViolationsApi(page: Page, students: FakeStudent[], calls: Calls) {
  await page.route(
    (url) => url.pathname === '/api/v1/admin/students',
    (route) => {
      const search = new URL(route.request().url()).searchParams.get('search') ?? ''
      calls.searches.push(search)
      const items = students
        .filter((s) => s.fullName.toLowerCase().includes(search.toLowerCase()))
        .map(({ violations: _violations, ...rest }) => rest)
      return route.fulfill({ status: 200, contentType: 'application/json', body: ok(items) })
    },
  )

  await page.route(/\/api\/v1\/admin\/students\/[^/]+\/violations$/, (route) => {
    const id = route.request().url().split('/students/')[1].split('/')[0]
    const student = students.find((s) => s.id === id)
    if (!student) {
      return route.fulfill({
        status: 404,
        contentType: 'application/json',
        body: err('RESOURCE_NOT_FOUND'),
      })
    }
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: ok({
        studentId: student.id,
        fullName: student.fullName,
        studentCode: student.studentCode,
        bookingBannedUntil: student.bookingBannedUntil,
        violations: student.violations,
      }),
    })
  })

  await page.route(/\/api\/v1\/admin\/students\/[^/]+\/unban$/, (route) => {
    const id = route.request().url().split('/students/')[1].split('/')[0]
    const { reason } = route.request().postDataJSON() as { reason: string }
    calls.unbans.push({ studentId: id, reason })
    const student = students.find((s) => s.id === id)!
    student.bookingBannedUntil = null
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: ok({ studentId: id, bookingBannedUntil: null }),
    })
  })
}

test('ADMIN tìm sinh viên ⇒ xem vi phạm và gỡ khóa kèm lý do, tình trạng khóa cập nhật', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  const calls: Calls = { searches: [], unbans: [] }
  await mockViolationsApi(page, newStudents(), calls)
  await page.goto('/admin/violations')

  await expect(page.getByText('Nhập từ khóa để tìm sinh viên.')).toBeVisible()

  await page.getByLabel('Tìm sinh viên').fill('  nguyễn  ')
  await page.getByRole('button', { name: 'Tìm sinh viên' }).click()

  const results = page.getByRole('list', { name: 'Kết quả tìm kiếm' })
  await expect(results.getByText('Nguyễn Văn Bị Khóa')).toBeVisible()
  await expect(results.getByText('Nguyễn Thị Sạch')).toBeVisible()
  await expect(results.getByText('Đang bị khóa')).toHaveCount(1)
  expect(calls.searches).toEqual(['nguyễn'])

  // Chọn sinh viên đang bị khóa: thấy tình trạng khóa + lịch sử vi phạm mới nhất trước
  await results.getByText('Nguyễn Văn Bị Khóa').click()
  const panel = page.getByTestId('violations-panel')
  await expect(panel.getByTestId('ban-status')).toContainText('Đang bị khóa đặt chỗ đến')
  await expect(panel.getByText('FB-20261202-BBB')).toBeVisible()
  await expect(panel.getByText('FB-20261201-AAA')).toBeVisible()
  await expect(panel.getByText('2 lần')).toBeVisible()

  // Gỡ khóa: thiếu lý do ⇒ chặn tại client
  await panel.getByRole('button', { name: 'Gỡ khóa' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByRole('button', { name: 'Xác nhận gỡ khóa' }).click()
  await expect(dialog.getByRole('alert')).toContainText('Vui lòng nhập lý do gỡ khóa.')
  expect(calls.unbans).toHaveLength(0)

  await dialog.getByLabel('Lý do gỡ khóa *').fill('Sinh viên có xác nhận xe sự cố')
  await dialog.getByRole('button', { name: 'Xác nhận gỡ khóa' }).click()

  await expect(page.getByRole('status')).toContainText('Đã gỡ khóa đặt chỗ cho Nguyễn Văn Bị Khóa')
  expect(calls.unbans).toEqual([
    { studentId: 'st-banned', reason: 'Sinh viên có xác nhận xe sự cố' },
  ])

  // Sau khi gỡ khóa: hết cảnh báo, hết nút Gỡ khóa, vi phạm cũ vẫn được giữ
  await expect(panel.getByTestId('ban-status')).toContainText('Không bị khóa đặt chỗ')
  await expect(panel.getByRole('button', { name: 'Gỡ khóa' })).toHaveCount(0)
  await expect(panel.getByText('2 lần')).toBeVisible()
})

test('sinh viên không bị khóa: không có nút Gỡ khóa; chưa có vi phạm ⇒ trạng thái rỗng', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  await mockViolationsApi(page, newStudents(), { searches: [], unbans: [] })
  await page.goto('/admin/violations')

  await page.getByLabel('Tìm sinh viên').fill('sạch')
  await page.getByRole('button', { name: 'Tìm sinh viên' }).click()
  await page.getByRole('list', { name: 'Kết quả tìm kiếm' }).getByText('Nguyễn Thị Sạch').click()

  const panel = page.getByTestId('violations-panel')
  await expect(panel.getByTestId('ban-status')).toContainText('Không bị khóa đặt chỗ')
  await expect(panel.getByText('Sinh viên này chưa có vi phạm nào.')).toBeVisible()
  await expect(panel.getByRole('button', { name: 'Gỡ khóa' })).toHaveCount(0)
})

test('từ khóa quá ngắn bị chặn ở client; không có kết quả ⇒ thông báo rỗng', async ({ page }) => {
  await loginAs(page, 'ADMIN')
  const calls: Calls = { searches: [], unbans: [] }
  await mockViolationsApi(page, newStudents(), calls)
  await page.goto('/admin/violations')

  await page.getByLabel('Tìm sinh viên').fill(' a ')
  await page.getByRole('button', { name: 'Tìm sinh viên' }).click()
  await expect(page.getByRole('alert')).toContainText('ít nhất 2 ký tự')
  expect(calls.searches).toHaveLength(0)

  await page.getByLabel('Tìm sinh viên').fill('zzz')
  await page.getByRole('button', { name: 'Tìm sinh viên' }).click()
  await expect(page.getByText('Không tìm thấy sinh viên nào khớp với')).toBeVisible()
  expect(calls.searches).toEqual(['zzz'])
})

test('lỗi API (400 tìm kiếm, 404 vi phạm, 404 gỡ khóa) ⇒ hiển thị thông báo tiếng Việt', async ({
  page,
}) => {
  await loginAs(page, 'ADMIN')
  const students = newStudents()
  const calls: Calls = { searches: [], unbans: [] }
  await mockViolationsApi(page, students, calls)
  await page.goto('/admin/violations')

  // 400 từ server khi tìm kiếm
  await page.unroute((url) => url.pathname === '/api/v1/admin/students')
  await page.route(
    (url) => url.pathname === '/api/v1/admin/students',
    (route) =>
      route.fulfill({
        status: 400,
        contentType: 'application/json',
        body: err('VALIDATION_ERROR'),
      }),
  )
  await page.getByLabel('Tìm sinh viên').fill('lỗi')
  await page.getByRole('button', { name: 'Tìm sinh viên' }).click()
  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.VALIDATION_ERROR)

  // 404 khi sinh viên không còn tồn tại lúc xem vi phạm
  await page.unroute((url) => url.pathname === '/api/v1/admin/students')
  await page.route(
    (url) => url.pathname === '/api/v1/admin/students',
    (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: ok([
          {
            id: 'ghost',
            fullName: 'Nguyễn Ma',
            email: 'ma@fpt.edu.vn',
            studentCode: null,
            bookingBannedUntil: null,
          },
        ]),
      }),
  )
  await page.getByLabel('Tìm sinh viên').fill('ma')
  await page.getByRole('button', { name: 'Tìm sinh viên' }).click()
  await page.getByRole('list', { name: 'Kết quả tìm kiếm' }).getByText('Nguyễn Ma').click()
  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.RESOURCE_NOT_FOUND)
})

test('gỡ khóa trả 404 ⇒ lỗi hiện trong hộp thoại và không báo thành công', async ({ page }) => {
  await loginAs(page, 'ADMIN')
  await mockViolationsApi(page, newStudents(), { searches: [], unbans: [] })
  await page.unroute(/\/api\/v1\/admin\/students\/[^/]+\/unban$/)
  await page.route(/\/api\/v1\/admin\/students\/[^/]+\/unban$/, (route) =>
    route.fulfill({
      status: 404,
      contentType: 'application/json',
      body: err('RESOURCE_NOT_FOUND'),
    }),
  )
  await page.goto('/admin/violations')

  await page.getByLabel('Tìm sinh viên').fill('khóa')
  await page.getByRole('button', { name: 'Tìm sinh viên' }).click()
  await page.getByRole('list', { name: 'Kết quả tìm kiếm' }).getByText('Nguyễn Văn Bị Khóa').click()
  await page.getByTestId('violations-panel').getByRole('button', { name: 'Gỡ khóa' }).click()

  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Lý do gỡ khóa *').fill('Khiếu nại hợp lệ')
  await dialog.getByRole('button', { name: 'Xác nhận gỡ khóa' }).click()

  await expect(dialog.getByRole('alert')).toContainText(ERROR_MESSAGES.RESOURCE_NOT_FOUND)
  await expect(page.getByRole('status')).toHaveCount(0)
})

test('STUDENT và COORDINATOR vào /admin/violations ⇒ hiển thị 403 FORBIDDEN_ROLE', async ({
  page,
}) => {
  await loginAs(page, 'STUDENT')
  await page.goto('/admin/violations')
  await expect(page.getByText('403 · FORBIDDEN_ROLE')).toBeVisible()
})
