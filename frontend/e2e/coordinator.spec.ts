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
      vehicle: {
        id: 'veh-1',
        name: 'F-Bus Vinhomes 01',
        licensePlate: '51B-123.45',
        color: 'Cam',
        capacity: 45,
        isActive: true,
      },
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

  // Điều phối nhận đúng xe tại bến: biển số + màu + tên xe
  const vehicleBadge = page.getByTestId('vehicle-badge')
  await expect(vehicleBadge).toContainText('51B-123.45')
  await expect(vehicleBadge).toContainText('Cam')
  await expect(vehicleBadge).toContainText('F-Bus Vinhomes 01')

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

// ---------- Bắt đầu đón, điểm danh & hoàn tất chuyến (#91) ----------

type TicketStatus = 'CONFIRMED' | 'BOARDED' | 'NO_SHOW'

interface BoardingState {
  status: 'LOCKED' | 'BOARDING' | 'COMPLETED' | 'OPEN'
  tickets: { id: string; name: string; code: string; status: TicketStatus }[]
  capacity: number
}

function buildTrip(state: BoardingState) {
  const count = (s: TicketStatus) => state.tickets.filter((t) => t.status === s).length
  return {
    id: 'trip-b1',
    tripCode: 'FB-BOARD-01',
    status: state.status,
    capacity: state.capacity,
    confirmedCount: state.tickets.length,
    boardedCount: count('BOARDED'),
    noShowCount: count('NO_SHOW'),
    waitlistCount: 0,
  }
}

function envelope(data: unknown) {
  return JSON.stringify({ success: true, data, message: 'OK' })
}

function errorEnvelope(code: string) {
  return JSON.stringify({ success: false, error: { code, message: code } })
}

/** Mock có trạng thái: roster, start-boarding, attendance và complete cùng thao tác trên một state. */
async function mockBoardingApi(
  page: import('@playwright/test').Page,
  state: BoardingState,
  calls: {
    attendance: { bookingId: string; status: string }[]
    started: number
    completed: number
  },
) {
  await page.route('**/api/v1/coordinator/trips/trip-b1/roster', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: envelope({
        trip: buildTrip(state),
        confirmedList: state.tickets.map((t) => ({
          bookingId: t.id,
          studentId: `st-${t.id}`,
          studentCode: t.code,
          fullName: t.name,
          status: t.status,
          boardedAt: t.status === 'BOARDED' ? '2030-06-01T06:20:00+07:00' : null,
        })),
        waitlist: [],
      }),
    }),
  )

  await page.route('**/api/v1/coordinator/trips/trip-b1/start-boarding', (route) => {
    calls.started += 1
    if (state.status !== 'LOCKED') {
      return route.fulfill({
        status: 409,
        contentType: 'application/json',
        body: errorEnvelope('INVALID_STATE_TRANSITION'),
      })
    }
    state.status = 'BOARDING'
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: envelope(buildTrip(state)),
    })
  })

  await page.route('**/api/v1/coordinator/trips/trip-b1/bookings/*/attendance', (route) => {
    const bookingId = route.request().url().split('/bookings/')[1].split('/')[0]
    const { status } = route.request().postDataJSON() as { status: TicketStatus }
    calls.attendance.push({ bookingId, status })
    if (state.status !== 'BOARDING') {
      return route.fulfill({
        status: 409,
        contentType: 'application/json',
        body: errorEnvelope('INVALID_STATE_TRANSITION'),
      })
    }
    const ticket = state.tickets.find((t) => t.id === bookingId)!
    ticket.status = status
    const trip = buildTrip(state)
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: envelope({
        bookingId,
        status,
        boardedAt: status === 'BOARDED' ? '2030-06-01T06:20:00+07:00' : null,
        checkedBy: status === 'CONFIRMED' ? null : 'coord-1',
        boardedCount: trip.boardedCount,
        confirmedCount: trip.confirmedCount,
        noShowCount: trip.noShowCount,
        capacity: trip.capacity,
      }),
    })
  })

  await page.route('**/api/v1/coordinator/trips/trip-b1/complete', (route) => {
    calls.completed += 1
    state.tickets.forEach((t) => {
      if (t.status === 'CONFIRMED') t.status = 'NO_SHOW'
    })
    state.status = 'COMPLETED'
    const trip = buildTrip(state)
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: envelope({
        tripId: 'trip-b1',
        status: 'COMPLETED',
        boardedCount: trip.boardedCount,
        noShowCount: trip.noShowCount,
        capacity: trip.capacity,
      }),
    })
  })
}

function newBoardingState(status: BoardingState['status'] = 'LOCKED'): BoardingState {
  return {
    status,
    capacity: 45,
    tickets: [
      { id: 'b1', name: 'Nguyễn Văn A', code: 'SE180001', status: 'CONFIRMED' },
      { id: 'b2', name: 'Trần Thị B', code: 'SE180002', status: 'CONFIRMED' },
      { id: 'b3', name: 'Lê Văn C', code: 'SE180003', status: 'CONFIRMED' },
    ],
  }
}

test('COORDINATOR bắt đầu đón ⇒ tick lên xe/vắng/hoàn tác, bộ đếm cập nhật, hoàn tất và xem tổng kết', async ({
  page,
}) => {
  await loginAs(page, 'COORDINATOR')
  const state = newBoardingState('LOCKED')
  const calls = {
    attendance: [] as { bookingId: string; status: string }[],
    started: 0,
    completed: 0,
  }
  await mockBoardingApi(page, state, calls)

  await page.goto('/coordinator/trips/trip-b1')

  // LOCKED: chưa có điều khiển điểm danh, chỉ có nút Bắt đầu đón khách
  await expect(page.getByTestId('reconcile')).toContainText('0 / 3 / 45')
  await expect(page.getByRole('button', { name: /Đánh dấu .* đã lên xe/ })).toHaveCount(0)
  await page.getByRole('button', { name: 'Bắt đầu đón khách' }).click()
  await expect(page.getByText('Đang đón khách', { exact: true }).first()).toBeVisible()
  expect(calls.started).toBe(1)
  await expect(page.getByRole('button', { name: 'Bắt đầu đón khách' })).toHaveCount(0)

  // Tick A lên xe, B vắng ⇒ bộ đếm cập nhật ngay
  await page.getByRole('button', { name: 'Đánh dấu Nguyễn Văn A đã lên xe' }).click()
  await expect(page.getByTestId('reconcile')).toContainText('1 / 3 / 45')
  await page.getByRole('button', { name: 'Đánh dấu Trần Thị B vắng mặt' }).click()
  await expect(
    page.getByRole('button', { name: 'Hoàn tác điểm danh của Trần Thị B' }),
  ).toBeVisible()

  // Hoàn tác B về CONFIRMED
  await page.getByRole('button', { name: 'Hoàn tác điểm danh của Trần Thị B' }).click()
  await expect(page.getByRole('button', { name: 'Hoàn tác điểm danh của Trần Thị B' })).toHaveCount(
    0,
  )
  expect(calls.attendance).toEqual([
    { bookingId: 'b1', status: 'BOARDED' },
    { bookingId: 'b2', status: 'NO_SHOW' },
    { bookingId: 'b2', status: 'CONFIRMED' },
  ])

  // Hoàn tất: hộp xác nhận nêu rõ số vé sẽ bị chốt vắng (B và C còn CONFIRMED)
  await page.getByRole('button', { name: 'Hoàn tất chuyến' }).click()
  await expect(page.getByTestId('will-be-no-show')).toHaveText('2')
  await page.getByRole('button', { name: 'Xác nhận hoàn tất' }).click()

  const summary = page.getByTestId('trip-summary')
  await expect(summary).toContainText('Lên xe: 1')
  await expect(summary).toContainText('Vắng mặt: 2')
  await expect(summary).toContainText('Sức chứa: 45')
  expect(calls.completed).toBe(1)

  // Chuyến đã COMPLETED ⇒ khóa điểm danh
  await expect(page.getByRole('button', { name: /Đánh dấu .* đã lên xe/ })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Hoàn tất chuyến' })).toHaveCount(0)
})

test('bắt đầu đón / điểm danh gặp 409 INVALID_STATE_TRANSITION ⇒ hiện lỗi tiếng Việt', async ({
  page,
}) => {
  await loginAs(page, 'COORDINATOR')
  const state = newBoardingState('LOCKED')
  const calls = {
    attendance: [] as { bookingId: string; status: string }[],
    started: 0,
    completed: 0,
  }
  await mockBoardingApi(page, state, calls)
  await page.goto('/coordinator/trips/trip-b1')

  // Chờ roster tải xong (LOCKED) rồi mới giả lập người khác đổi trạng thái chuyến ⇒ server trả 409
  await expect(page.getByRole('button', { name: 'Bắt đầu đón khách' })).toBeVisible()
  state.status = 'OPEN'
  await page.getByRole('button', { name: 'Bắt đầu đón khách' }).click()
  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.INVALID_STATE_TRANSITION)
  // Roster được tải lại theo trạng thái thật: OPEN ⇒ không còn nút bắt đầu đón
  await expect(page.getByRole('button', { name: 'Bắt đầu đón khách' })).toHaveCount(0)
})

test('chuyến BOARDING mà server đã chuyển COMPLETED ⇒ điểm danh báo 409 và khóa điều khiển', async ({
  page,
}) => {
  await loginAs(page, 'COORDINATOR')
  const state = newBoardingState('BOARDING')
  const calls = {
    attendance: [] as { bookingId: string; status: string }[],
    started: 0,
    completed: 0,
  }
  await mockBoardingApi(page, state, calls)
  await page.goto('/coordinator/trips/trip-b1')

  await expect(page.getByRole('button', { name: 'Đánh dấu Nguyễn Văn A đã lên xe' })).toBeEnabled()
  state.status = 'COMPLETED'
  await page.getByRole('button', { name: 'Đánh dấu Nguyễn Văn A đã lên xe' }).click()

  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.INVALID_STATE_TRANSITION)
  await expect(page.getByTestId('trip-summary')).toBeVisible()
  await expect(page.getByRole('button', { name: /Đánh dấu .* đã lên xe/ })).toHaveCount(0)
})

test('chuyến chưa chốt (OPEN) chỉ xem: không có nút đón khách, điểm danh hay hoàn tất', async ({
  page,
}) => {
  await loginAs(page, 'COORDINATOR')
  const state = newBoardingState('OPEN')
  const calls = {
    attendance: [] as { bookingId: string; status: string }[],
    started: 0,
    completed: 0,
  }
  await mockBoardingApi(page, state, calls)

  await page.goto('/coordinator/trips/trip-b1')

  await expect(page.getByRole('heading', { name: 'FB-BOARD-01' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Bắt đầu đón khách' })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Hoàn tất chuyến' })).toHaveCount(0)
  await expect(page.getByRole('button', { name: /Đánh dấu .* đã lên xe/ })).toHaveCount(0)
})
