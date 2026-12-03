import { expect, loginAs, mockApi, test } from './fixtures'
import { ERROR_MESSAGES } from '../src/shared/errorMessages'

const STOPS = [
  {
    id: 'stop-campus',
    code: 'FPTU_HCM',
    name: 'Đại học FPT TP.HCM',
    address: 'Lô E2a-7, Đường D1, Khu Công nghệ cao, TP. Thủ Đức',
    isCampus: true,
    isActive: true,
  },
  {
    id: 'stop-vinhomes',
    code: 'VINHOMES',
    name: 'Vinhomes Grand Park',
    address: 'Nguyễn Xiển, Long Thạnh Mỹ, TP. Thủ Đức',
    isCampus: false,
    isActive: true,
  },
  {
    id: 'stop-ktx',
    code: 'KTX_DHQG',
    name: 'KTX Khu B ĐHQG',
    address: 'Khu đô thị ĐHQG, TP. Thủ Đức',
    isCampus: false,
    isActive: true,
  },
]

interface MockTrip {
  id: string
  tripCode: string
  serviceDate: string
  slotKey: string
  direction: string
  originStop: { id: string; code: string; name: string }
  destinationStop: { id: string; code: string; name: string }
  departureTime: string
  vehicleLabel: string | null
  vehicle?: {
    id: string
    name: string
    licensePlate: string
    color: string
    capacity: number
    isActive: boolean
  } | null
  capacity: number
  availableSeats: number
  waitlistCount: number
  status: string
  myBooking: null | { id: string; status: string; waitlistPosition: number | null }
}

function todayIso(): string {
  const now = new Date()
  const year = now.getFullYear()
  const month = String(now.getMonth() + 1).padStart(2, '0')
  const day = String(now.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

test('STUDENT tra cứu chuyến theo bộ lọc, xem đủ thông tin và đặt chỗ / vào hàng chờ', async ({
  page,
}) => {
  await loginAs(page, 'STUDENT')

  const serviceDate = todayIso()
  const trips: MockTrip[] = [
    {
      id: 'trip-open-seats',
      tripCode: 'FB-20261202-01',
      serviceDate,
      slotKey: 'SLOT_1_MORNING',
      direction: 'TO_CAMPUS',
      originStop: { id: 'stop-vinhomes', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
      destinationStop: { id: 'stop-campus', code: 'FPTU_HCM', name: 'Đại học FPT TP.HCM' },
      departureTime: `${serviceDate}T06:30:00+07:00`,
      vehicleLabel: 'F-Bus 01 (51B-123.45)',
      vehicle: {
        id: 'veh-1',
        name: 'F-Bus Vinhomes 01',
        licensePlate: '51B-123.45',
        color: 'Cam',
        capacity: 45,
        isActive: true,
      },
      capacity: 45,
      availableSeats: 12,
      waitlistCount: 0,
      status: 'OPEN',
      myBooking: null,
    },
    {
      id: 'trip-full-waitlist',
      tripCode: 'FB-20261202-02',
      serviceDate,
      slotKey: 'SLOT_2_MORNING',
      direction: 'TO_CAMPUS',
      originStop: { id: 'stop-ktx', code: 'KTX_DHQG', name: 'KTX Khu B ĐHQG' },
      destinationStop: { id: 'stop-campus', code: 'FPTU_HCM', name: 'Đại học FPT TP.HCM' },
      departureTime: `${serviceDate}T09:30:00+07:00`,
      vehicleLabel: 'F-Bus 02',
      capacity: 30,
      availableSeats: 0,
      waitlistCount: 4,
      status: 'OPEN',
      myBooking: null,
    },
    {
      id: 'trip-locked',
      tripCode: 'FB-20261202-03',
      serviceDate,
      slotKey: 'SLOT_3_AFTERNOON',
      direction: 'FROM_CAMPUS',
      originStop: { id: 'stop-campus', code: 'FPTU_HCM', name: 'Đại học FPT TP.HCM' },
      destinationStop: { id: 'stop-vinhomes', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
      departureTime: `${serviceDate}T13:00:00+07:00`,
      vehicleLabel: null,
      capacity: 45,
      availableSeats: 10,
      waitlistCount: 0,
      status: 'LOCKED',
      myBooking: null,
    },
  ]

  let getTripsCalls = 0
  const capturedQueries: URLSearchParams[] = []
  const bookingBodies: Array<{ tripId: string; joinWaitlistIfFull: boolean }> = []

  await mockApi(page, '/stops', STOPS)

  await page.route('**/api/v1/trips?*', async (route) => {
    const url = new URL(route.request().url())
    getTripsCalls += 1
    capturedQueries.push(new URLSearchParams(url.searchParams))
    const direction = url.searchParams.get('Direction')
    const originStopId = url.searchParams.get('OriginStopId')
    const destinationStopId = url.searchParams.get('DestinationStopId')

    const filtered = trips.filter((trip) => {
      if (direction && trip.direction !== direction) return false
      if (originStopId && trip.originStop.id !== originStopId) return false
      if (destinationStopId && trip.destinationStop.id !== destinationStopId) return false
      return true
    })

    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: filtered, message: 'OK' }),
    })
  })

  await page.route('**/api/v1/trips/trip-open-seats/bookings', async (route) => {
    const parsed = route.request().postDataJSON() as { joinWaitlistIfFull: boolean }
    bookingBodies.push({ tripId: 'trip-open-seats', joinWaitlistIfFull: parsed.joinWaitlistIfFull })
    trips[0].availableSeats = 11
    trips[0].myBooking = { id: 'booking-1', status: 'CONFIRMED', waitlistPosition: null }
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: {
          bookingId: 'booking-1',
          tripId: 'trip-open-seats',
          status: 'CONFIRMED',
          waitlistPosition: null,
          createdAt: '2026-12-02T01:00:00Z',
        },
        message: 'OK',
      }),
    })
  })

  await page.route('**/api/v1/trips/trip-full-waitlist/bookings', async (route) => {
    const parsed = route.request().postDataJSON() as { joinWaitlistIfFull: boolean }
    bookingBodies.push({
      tripId: 'trip-full-waitlist',
      joinWaitlistIfFull: parsed.joinWaitlistIfFull,
    })
    trips[1].waitlistCount = 5
    trips[1].myBooking = { id: 'booking-2', status: 'WAITLISTED', waitlistPosition: 5 }
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: {
          bookingId: 'booking-2',
          tripId: 'trip-full-waitlist',
          status: 'WAITLISTED',
          waitlistPosition: 5,
          createdAt: '2026-12-02T01:05:00Z',
        },
        message: 'OK',
      }),
    })
  })

  await page.goto('/trips')

  // Mặc định ngày hôm nay và hiển thị đủ 3 chuyến (không hiện badge Slot trên TripCard)
  await expect(page.getByLabel('Ngày chạy')).toHaveValue(serviceDate)
  await expect(page.getByText('FB-20261202-01')).toBeVisible()
  await expect(page.getByText(/Slot 1/)).toHaveCount(0)
  await expect(page.getByText('12/45 ghế')).toBeVisible()
  await expect(page.getByText('0/30 ghế')).toBeVisible()
  await expect(page.getByText('Hàng chờ: 4')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Không thể đặt (Đã chốt)' })).toBeDisabled()

  // Biển số + màu + tên xe nổi bật; chuyến cũ chưa có xe thì rơi về nhãn vehicleLabel
  const vehicleBadge = page.getByTestId('vehicle-badge')
  await expect(vehicleBadge).toHaveCount(1)
  await expect(vehicleBadge).toContainText('51B-123.45')
  await expect(vehicleBadge).toContainText('Cam')
  await expect(vehicleBadge).toContainText('F-Bus Vinhomes 01')
  await expect(vehicleBadge.getByText('51B-123.45')).toHaveClass(/font-mono/)
  await expect(vehicleBadge.getByText('51B-123.45')).toHaveClass(/font-semibold/)
  await expect(page.getByText('F-Bus 02')).toBeVisible()

  // Sinh viên không bao giờ yêu cầu bản nháp
  expect(capturedQueries.every((query) => !query.has('IncludeDraft'))).toBe(true)

  // Đặt chỗ chuyến còn ghế
  const initialCalls = getTripsCalls
  await page.getByRole('button', { name: 'Đặt chỗ' }).click()
  await expect(page.getByRole('status')).toContainText('Đã có chỗ')
  expect(bookingBodies[0]).toEqual({ tripId: 'trip-open-seats', joinWaitlistIfFull: false })
  await expect.poll(() => getTripsCalls).toBeGreaterThan(initialCalls)
  await expect(page.getByText('Vé của tôi: Đã có chỗ')).toBeVisible()

  // Vào hàng chờ chuyến hết ghế
  const callsBeforeWaitlist = getTripsCalls
  await page.getByRole('button', { name: 'Vào hàng chờ' }).click()
  await expect(page.getByRole('status')).toContainText('Đang chờ #5')
  expect(bookingBodies[1]).toEqual({ tripId: 'trip-full-waitlist', joinWaitlistIfFull: true })
  await expect.poll(() => getTripsCalls).toBeGreaterThan(callsBeforeWaitlist)
  await expect(page.getByText('Vé của tôi: Đang chờ #5')).toBeVisible()

  // Thanh chip Giờ khởi hành: hiển thị động các giờ từ danh sách chuyến và lọc theo giờ thực tế
  const timeGroup = page.getByRole('group', { name: 'Giờ khởi hành' })
  await expect(timeGroup.getByRole('button', { name: 'Tất cả giờ' })).toHaveAttribute(
    'aria-pressed',
    'true',
  )
  await expect(timeGroup.getByRole('button', { name: '06:30' })).toBeVisible()
  await expect(timeGroup.getByRole('button', { name: '09:30' })).toBeVisible()
  await expect(timeGroup.getByRole('button', { name: '13:00' })).toBeVisible()
  await timeGroup.getByRole('button', { name: '06:30' }).click()
  await expect(page.getByText('1 chuyến')).toBeVisible()
  await expect(page.getByText('FB-20261202-01')).toBeVisible()
  await page.getByRole('button', { name: 'Đặt lại bộ lọc' }).click()
  await expect(page.getByText('3 chuyến')).toBeVisible()

  // Lọc theo chiều TO_CAMPUS ⇒ chip 13:00 (chuyến FROM_CAMPUS) không còn; thêm lọc điểm đón Vinhomes Grand Park
  await page.getByRole('button', { name: 'Đến ĐH FPT' }).click()
  await expect(timeGroup.getByRole('button', { name: '13:00' })).toHaveCount(0)
  await page.getByRole('combobox', { name: 'Điểm đón' }).click()
  await page.getByRole('option', { name: 'Vinhomes Grand Park' }).click()

  await expect(page.getByText('1 chuyến')).toBeVisible()
  await expect(page.getByText('FB-20261202-01')).toBeVisible()
  await expect(page.getByText('0/30 ghế')).not.toBeVisible()
  const lastQuery = capturedQueries[capturedQueries.length - 1]
  expect(lastQuery.get('Direction')).toBe('TO_CAMPUS')
  expect(lastQuery.get('OriginStopId')).toBe('stop-vinhomes')
})

const ERROR_CASES = [
  { code: 'TRIP_FULL', status: 409 },
  { code: 'SLOT_CONFLICT', status: 409 },
  { code: 'BOOKING_BANNED', status: 403 },
  { code: 'BOOKING_WINDOW_CLOSED', status: 422 },
] as const

for (const errorCase of ERROR_CASES) {
  test(`hiển thị thông báo tiếng Việt cho mã lỗi ${errorCase.code}`, async ({ page }) => {
    await loginAs(page, 'STUDENT')
    const serviceDate = todayIso()

    await mockApi(page, '/stops', STOPS)
    await mockApi(page, '/trips', [
      {
        id: 'trip-err',
        tripCode: 'FB-ERR-01',
        serviceDate,
        slotKey: 'SLOT_1_MORNING',
        direction: 'TO_CAMPUS',
        originStop: { id: 'stop-vinhomes', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
        destinationStop: { id: 'stop-campus', code: 'FPTU_HCM', name: 'Đại học FPT TP.HCM' },
        departureTime: `${serviceDate}T06:30:00+07:00`,
        vehicleLabel: 'F-Bus 01',
        capacity: 45,
        availableSeats: 5,
        waitlistCount: 0,
        status: 'OPEN',
        myBooking: null,
      },
    ])
    await mockApi(
      page,
      '/trips/trip-err/bookings',
      { code: errorCase.code, message: errorCase.code },
      errorCase.status,
    )

    await page.goto('/trips')
    await page.getByRole('button', { name: 'Đặt chỗ' }).click()
    await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES[errorCase.code])
  })
}

test('hiển thị giờ dự kiến đến và dialog bản đồ tuyến Leaflet (chặn tile.openstreetmap.org); ẩn khi thiếu tuyến', async ({
  page,
}) => {
  await page.route('**/*tile.openstreetmap.org/**', (route) => route.abort())
  await loginAs(page, 'STUDENT')
  const serviceDate = todayIso()

  const stopsWithCoords = [
    { ...STOPS[0], latitude: 10.8411, longitude: 106.8098 },
    { ...STOPS[1], latitude: 10.8425, longitude: 106.8321 },
    { ...STOPS[2], latitude: null, longitude: null },
  ]

  await mockApi(page, '/stops/routes', [
    {
      stopId: 'stop-vinhomes',
      distanceMeters: 5400,
      durationSeconds: 780,
      geometry: [
        [106.8321, 10.8425],
        [106.821, 10.842],
        [106.8098, 10.8411],
      ],
      computedAt: `${serviceDate}T00:00:00+07:00`,
    },
  ])
  await mockApi(page, '/stops', stopsWithCoords)
  await mockApi(page, '/trips', [
    {
      id: 'trip-with-route',
      tripCode: 'FB-ROUTE-01',
      serviceDate,
      slotKey: 'SLOT_1_MORNING',
      direction: 'TO_CAMPUS',
      originStop: { id: 'stop-vinhomes', code: 'VINHOMES', name: 'Vinhomes Grand Park' },
      destinationStop: { id: 'stop-campus', code: 'FPTU_HCM', name: 'Đại học FPT TP.HCM' },
      departureTime: `${serviceDate}T06:30:00+07:00`,
      estimatedArrivalTime: `${serviceDate}T06:43:00+07:00`,
      vehicleLabel: 'F-Bus 01',
      capacity: 45,
      availableSeats: 12,
      waitlistCount: 0,
      status: 'OPEN',
      myBooking: null,
    },
    {
      id: 'trip-without-route',
      tripCode: 'FB-NOROUTE-02',
      serviceDate,
      slotKey: 'SLOT_2_MORNING',
      direction: 'TO_CAMPUS',
      originStop: { id: 'stop-ktx', code: 'KTX_DHQG', name: 'KTX Khu B ĐHQG' },
      destinationStop: { id: 'stop-campus', code: 'FPTU_HCM', name: 'Đại học FPT TP.HCM' },
      departureTime: `${serviceDate}T08:30:00+07:00`,
      estimatedArrivalTime: null,
      vehicleLabel: 'F-Bus 02',
      capacity: 45,
      availableSeats: 10,
      waitlistCount: 0,
      status: 'OPEN',
      myBooking: null,
    },
  ])

  await page.goto('/trips')

  await expect(page.getByText('Dự kiến đến 06:43')).toBeVisible()
  await expect(page.getByText('Dự kiến đến')).toHaveCount(1)
  const viewRouteButtons = page.getByRole('button', { name: 'Xem tuyến' })
  await expect(viewRouteButtons).toHaveCount(1)

  await viewRouteButtons.first().click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toContainText('5.4 km')
  await expect(dialog).toContainText('13 phút')
  await expect(dialog.locator('.leaflet-container')).toBeVisible()
  await expect(dialog.locator('.leaflet-marker-icon')).toHaveCount(2)
  await expect(dialog.locator('path.leaflet-interactive')).toHaveCount(1)
  await expect(dialog).toContainText('OpenStreetMap')
})
