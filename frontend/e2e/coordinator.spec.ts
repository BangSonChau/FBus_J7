import { ERROR_MESSAGES } from '../src/shared/errorMessages'
import { expect, loginAs, mockApi, test } from './fixtures'

function todayIso(): string {
  const now = new Date()
  const y = now.getFullYear()
  const m = String(now.getMonth() + 1).padStart(2, '0')
  const d = String(now.getDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

test('COORDINATOR xem danh sách chuyến theo ngày (mặc định hôm nay, đổi Ngày mai) và chỉ xem', async ({
  page,
}) => {
  await loginAs(page, 'COORDINATOR')
  const today = todayIso()

  const queriedDates: string[] = []
  await page.route('**/api/v1/trips?*', (route) => {
    const date = new URL(route.request().url()).searchParams.get('Date') ?? ''
    queriedDates.push(date)
    const items =
      date === today
        ? [
            {
              id: 'trip-c1',
              tripCode: 'FB-COORD-01',
              serviceDate: today,
              slotKey: 'SLOT_1_MORNING',
              direction: 'TO_CAMPUS',
              originStop: { id: 's1', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
              destinationStop: { id: 's0', code: 'FPTU_HCM', name: 'Đại học FPT' },
              departureTime: `${today}T06:30:00+07:00`,
              vehicleLabel: 'F-Bus 01',
              capacity: 45,
              availableSeats: 5,
              waitlistCount: 2,
              status: 'LOCKED',
              myBooking: null,
            },
          ]
        : []

    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: items, message: 'OK' }),
    })
  })

  await page.goto('/coordinator')

  await expect(page.getByLabel('Ngày chạy')).toHaveValue(today)
  await expect(page.getByText('06:30')).toBeVisible()
  await expect(page.getByText('FB-COORD-01')).toBeVisible()
  await expect(page.getByText('Vinhomes Grand Park')).toBeVisible()

  // Chế độ chỉ xem: không có nút sửa/hủy/mở chuyến
  await expect(page.getByRole('button', { name: 'Đổi giờ' })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Hủy chuyến' })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Mở chuyến xe' })).toHaveCount(0)

  // Chuyển sang Ngày mai (không có chuyến) ⇒ hiện trạng thái rỗng
  await page.getByRole('button', { name: 'Ngày mai' }).click()
  await expect(page.getByText('Không có chuyến xe nào trong ngày này')).toBeVisible()
  expect(queriedDates).toContain(today)
})

test('COORDINATOR mở chuyến ⇒ xem roster tách 2 danh sách Có chỗ & Chờ kèm bộ số đối chiếu', async ({
  page,
}) => {
  await loginAs(page, 'COORDINATOR')
  const today = todayIso()

  await mockApi(page, '/trips', [
    {
      id: 'trip-c1',
      tripCode: 'FB-COORD-01',
      serviceDate: today,
      slotKey: 'SLOT_1_MORNING',
      direction: 'TO_CAMPUS',
      originStop: { id: 's1', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
      destinationStop: { id: 's0', code: 'FPTU_HCM', name: 'Đại học FPT' },
      departureTime: `${today}T06:30:00+07:00`,
      vehicleLabel: null,
      capacity: 45,
      availableSeats: 0,
      waitlistCount: 2,
      status: 'LOCKED',
      myBooking: null,
    },
  ])

  await mockApi(page, '/coordinator/trips/trip-c1/roster', {
    trip: {
      id: 'trip-c1',
      tripCode: 'FB-COORD-01',
      status: 'LOCKED',
      capacity: 45,
      confirmedCount: 45,
      boardedCount: 10,
      noShowCount: 1,
      waitlistCount: 2,
    },
    confirmedList: [
      {
        bookingId: 'b1',
        studentId: 'st1',
        studentCode: 'SE180001',
        fullName: 'Nguyễn Văn A',
        status: 'CONFIRMED',
        boardedAt: null,
      },
      {
        bookingId: 'b2',
        studentId: 'st2',
        studentCode: 'SE180002',
        fullName: 'Trần Thị B',
        status: 'BOARDED',
        boardedAt: `${today}T06:20:00+07:00`,
      },
    ],
    waitlist: [
      {
        bookingId: 'w2',
        studentId: 'st4',
        studentCode: 'SE180004',
        fullName: 'Phạm Văn D',
        queueSeq: 2,
        waitlistPosition: 2,
        status: 'WAITLISTED',
      },
      {
        bookingId: 'w1',
        studentId: 'st3',
        studentCode: 'SE180003',
        fullName: 'Lê Văn C',
        queueSeq: 1,
        waitlistPosition: 1,
        status: 'WAITLISTED',
      },
    ],
  })

  await page.goto('/coordinator')
  await page.getByRole('link', { name: 'Xem danh sách' }).click()

  await expect(page).toHaveURL(/\/coordinator\/trips\/trip-c1$/)
  await expect(page.getByRole('heading', { name: 'FB-COORD-01' })).toBeVisible()

  await expect(page.getByText('Danh sách có chỗ')).toBeVisible()
  await expect(page.getByText('Nguyễn Văn A')).toBeVisible()
  await expect(page.getByText('SE180001')).toBeVisible()
  await expect(page.getByText('Trần Thị B')).toBeVisible()

  await expect(page.getByText('Danh sách chờ')).toBeVisible()
  await expect(page.getByText('#1')).toBeVisible()
  await expect(page.getByText('Lê Văn C')).toBeVisible()
  await expect(page.getByText('#2')).toBeVisible()
  await expect(page.getByText('Phạm Văn D')).toBeVisible()

  // Đúng thứ tự queueSeq: Lê Văn C (#1) đứng trước Phạm Văn D (#2)
  const waitlistSection = page.locator('ul').nth(1)
  const itemsText = await waitlistSection.locator('li').allTextContents()
  expect(itemsText[0]).toContain('Lê Văn C')
  expect(itemsText[1]).toContain('Phạm Văn D')
})

test('lỗi 403 / 404 khi xem roster ⇒ hiển thị thông báo tiếng Việt; STUDENT bị chặn 403', async ({
  page,
}) => {
  await loginAs(page, 'COORDINATOR')
  await mockApi(
    page,
    '/coordinator/trips/missing-trip/roster',
    { code: 'RESOURCE_NOT_FOUND', message: 'not found' },
    404,
  )

  await page.goto('/coordinator/trips/missing-trip')
  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.RESOURCE_NOT_FOUND)

  await page.unroute('**/api/v1/coordinator/trips/missing-trip/roster')
  await mockApi(
    page,
    '/coordinator/trips/missing-trip/roster',
    { code: 'FORBIDDEN_ROLE', message: 'forbidden' },
    403,
  )
  await page.reload()
  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.FORBIDDEN_ROLE)

  await loginAs(page, 'STUDENT')
  await page.goto('/coordinator')
  await expect(page.getByText('403 · FORBIDDEN_ROLE')).toBeVisible()
})
