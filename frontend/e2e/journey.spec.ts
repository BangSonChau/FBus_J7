import type { Locator, Page } from '@playwright/test'
import { ERROR_MESSAGES } from '../src/shared/errorMessages'
import { expect, loginAs, mockApi, test } from './fixtures'

const CAMPUS = { id: 'stop-campus', code: 'FPTU_HCM', name: 'Đại học FPT TP.HCM' }
const VINHOMES = { id: 'stop-vinhomes', code: 'VINHOMES', name: 'Vinhomes Grand Park' }
const GTVT = { id: 'stop-gtvt', code: 'DH_GTVT', name: 'ĐH Giao thông Vận tải' }
const KTX = { id: 'stop-ktx', code: 'KTX_DHQG', name: 'KTX Khu B ĐHQG' }

// Vinhomes đứng đầu danh sách ngoài trường ⇒ bản đồ chọn điểm căn giữa tại đây.
const STOPS = [
  {
    ...CAMPUS,
    address: 'Khu Công nghệ cao',
    isCampus: true,
    isActive: true,
    latitude: 10.8411,
    longitude: 106.8098,
  },
  {
    ...VINHOMES,
    address: 'Nguyễn Xiển',
    isCampus: false,
    isActive: true,
    latitude: 10.8425,
    longitude: 106.8321,
  },
  {
    ...GTVT,
    address: 'Linh Trung',
    isCampus: false,
    isActive: true,
    latitude: 10.85,
    longitude: 106.84,
  },
  {
    ...KTX,
    address: 'Khu đô thị ĐHQG',
    isCampus: false,
    isActive: true,
    latitude: 10.878,
    longitude: 106.806,
  },
]

function daysAheadIso(days: number): string {
  const d = new Date()
  d.setDate(d.getDate() + days)
  const month = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${d.getFullYear()}-${month}-${day}`
}

const SERVICE_DATE = daysAheadIso(3)

interface MockTrip {
  id: string
  tripCode: string
  serviceDate: string
  slotKey: string
  direction: 'FROM_CAMPUS' | 'TO_CAMPUS'
  originStop: { id: string; code: string; name: string }
  destinationStop: { id: string; code: string; name: string }
  departureTime: string
  estimatedArrivalTime?: string | null
  vehicleLabel: string | null
  capacity: number
  availableSeats: number
  waitlistCount: number
  status: string
  myBooking: null | { id: string; status: string; waitlistPosition: number | null }
}

function fromCampusTrip(
  id: string,
  stop: typeof VINHOMES,
  time: string,
  overrides: Partial<MockTrip> = {},
): MockTrip {
  return {
    id,
    tripCode: id.toUpperCase(),
    serviceDate: SERVICE_DATE,
    slotKey: 'SLOT_1_MORNING',
    direction: 'FROM_CAMPUS',
    originStop: CAMPUS,
    destinationStop: stop,
    departureTime: `${SERVICE_DATE}T${time}:00+07:00`,
    estimatedArrivalTime: null,
    vehicleLabel: 'F-Bus 01',
    capacity: 45,
    availableSeats: 12,
    waitlistCount: 0,
    status: 'OPEN',
    myBooking: null,
    ...overrides,
  }
}

function toCampusTrip(id: string, stop: typeof VINHOMES, time: string): MockTrip {
  return {
    ...fromCampusTrip(id, stop, time),
    direction: 'TO_CAMPUS',
    originStop: stop,
    destinationStop: CAMPUS,
  }
}

interface Captured {
  tripQueries: URLSearchParams[]
  googleRequests: string[]
}

async function setup(page: Page, trips: MockTrip[], stops: unknown = STOPS): Promise<Captured> {
  const captured: Captured = { tripQueries: [], googleRequests: [] }
  await page.route('**/*tile.openstreetmap.org/**', (route) => route.abort())
  await page.route('**/www.google.com/**', async (route) => {
    captured.googleRequests.push(route.request().url())
    await route.fulfill({
      status: 200,
      contentType: 'text/html',
      body: '<html><body>stub</body></html>',
    })
  })
  await loginAs(page, 'STUDENT')
  await mockApi(page, '/stops', stops)
  await page.route('**/api/v1/trips?*', async (route) => {
    const url = new URL(route.request().url())
    captured.tripQueries.push(new URLSearchParams(url.searchParams))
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
  return captured
}

async function openJourney(page: Page) {
  await page.goto('/journey')
  await page.getByLabel('Ngày chạy').fill(SERVICE_DATE)
  await page.getByLabel('Đi từ lúc').fill('05:00')
}

/** Bấm lệch tâm bản đồ (tâm trùng marker của Vinhomes nên bấm đúng tâm sẽ mở popup chứ không chọn điểm). */
async function pickHome(page: Page, dx = 60, dy = 60) {
  const map = page.locator('.leaflet-container')
  await map.scrollIntoViewIfNeeded()
  const box = await map.boundingBox()
  if (!box) throw new Error('map not visible')
  await map.click({ position: { x: box.width / 2 + dx, y: box.height / 2 + dy } })
}

function card(page: Page, name: string): Locator {
  return page.getByTestId('journey-stop-card').filter({ hasText: name })
}

test('journey_BeforePickingHome_AsksToPickAndShowsNoResults', async ({ page }) => {
  const captured = await setup(page, [])
  await openJourney(page)

  await expect(page.getByText('Bấm vào bản đồ để chọn điểm nhà của bạn')).toBeVisible()
  await expect(page.getByTestId('journey-stop-card')).toHaveCount(0)
  await expect(page.locator('iframe')).toHaveCount(0)
  expect(captured.googleRequests).toHaveLength(0)
})

test('journey_FromCampus_ShowsTwoNearestStopsWithEligibleTripsOnly', async ({ page }) => {
  const trips = [
    fromCampusTrip('fb-j-vin-1', VINHOMES, '06:30', {
      estimatedArrivalTime: `${SERVICE_DATE}T06:43:00+07:00`,
    }),
    fromCampusTrip('fb-j-vin-full', VINHOMES, '06:00', { availableSeats: 0 }),
    fromCampusTrip('fb-j-vin-locked', VINHOMES, '06:10', { status: 'LOCKED' }),
    fromCampusTrip('fb-j-vin-early', VINHOMES, '04:00'),
    fromCampusTrip('fb-j-vin-late', VINHOMES, '09:00'),
    fromCampusTrip('fb-j-ktx-1', KTX, '06:30'),
  ]
  const captured = await setup(page, trips)
  await openJourney(page)
  await pickHome(page)

  await expect(page.getByTestId('journey-stop-card')).toHaveCount(2)
  await expect(card(page, VINHOMES.name)).toBeVisible()
  await expect(card(page, GTVT.name)).toBeVisible()
  await expect(page.getByText(KTX.name)).toHaveCount(0)

  // Vinhomes: chỉ chuyến hợp lệ sớm nhất (bỏ hết ghế, đã chốt, trước giờ đi, và chuyến muộn hơn).
  await expect(card(page, VINHOMES.name).getByText('FB-J-VIN-1', { exact: true })).toBeVisible()
  await expect(page.getByText('FB-J-VIN-FULL')).toHaveCount(0)
  await expect(page.getByText('FB-J-VIN-LOCKED')).toHaveCount(0)
  await expect(page.getByText('FB-J-VIN-EARLY')).toHaveCount(0)
  await expect(page.getByText('FB-J-VIN-LATE')).toHaveCount(0)
  await expect(card(page, VINHOMES.name)).toContainText('Dự kiến tới trạm 06:43')

  // GTVT không có chuyến nào.
  await expect(card(page, GTVT.name)).toContainText('Chưa có chuyến F-Bus phù hợp')
  await expect(
    card(page, GTVT.name).getByRole('button', { name: 'Xem đường đi công cộng' }),
  ).toBeVisible()

  // Chỉ hỏi chuyến của hai trạm gần nhất, theo chiều và trạm; không gửi tọa độ nhà.
  const stopIds = captured.tripQueries.map((q) => q.get('DestinationStopId'))
  expect(new Set(stopIds)).toEqual(new Set([VINHOMES.id, GTVT.id]))
  for (const query of captured.tripQueries) {
    expect(query.get('Direction')).toBe('FROM_CAMPUS')
    expect(query.get('Date')).toBe(SERVICE_DATE)
    expect([...query.keys()].sort()).toEqual(['Date', 'DestinationStopId', 'Direction'])
  }
  await expect(page.getByText('Điểm này khá xa các trạm')).toHaveCount(0)
})

test('journey_ToCampus_UsesOriginStopIdAndOriginIsHome', async ({ page }) => {
  const captured = await setup(page, [
    toCampusTrip('fb-j-to-vin', VINHOMES, '06:30'),
    toCampusTrip('fb-j-to-gtvt', GTVT, '06:45'),
  ])
  await openJourney(page)
  await page.getByRole('button', { name: 'Từ nhà đến trường' }).click()
  await pickHome(page)

  await expect(card(page, VINHOMES.name).getByText('FB-J-TO-VIN', { exact: true })).toBeVisible()
  expect(captured.tripQueries.length).toBeGreaterThan(0)
  for (const query of captured.tripQueries) {
    expect(query.get('Direction')).toBe('TO_CAMPUS')
    expect(query.get('OriginStopId')).not.toBeNull()
    expect(query.get('DestinationStopId')).toBeNull()
  }

  // Chiều đến trường: điểm đi là nhà, điểm đến là trạm.
  const link = card(page, VINHOMES.name).getByRole('link', { name: 'Mở trên Google Maps' })
  await expect(link).toHaveAttribute(
    'href',
    /^https:\/\/www\.google\.com\/maps\/dir\/\?api=1&origin=10\.\d+,106\.\d+&destination=10\.8425,106\.8321&travelmode=transit$/,
  )
})

test('journey_OpenTransitEmbed_LoadsIframeOnlyAfterClick', async ({ page }) => {
  const captured = await setup(page, [fromCampusTrip('fb-j-vin-1', VINHOMES, '06:30')])
  await openJourney(page)
  await pickHome(page)
  await expect(card(page, VINHOMES.name)).toBeVisible()

  // Trước khi bấm: chưa có khung và chưa có request nào tới Google, nhưng đường dẫn dự phòng đã có.
  await expect(page.locator('iframe')).toHaveCount(0)
  expect(captured.googleRequests).toHaveLength(0)
  const link = card(page, VINHOMES.name).getByRole('link', { name: 'Mở trên Google Maps' })
  await expect(link).toBeVisible()
  await expect(link).toHaveAttribute('target', '_blank')
  await expect(link).toHaveAttribute(
    'href',
    /^https:\/\/www\.google\.com\/maps\/dir\/\?api=1&origin=10\.8425,106\.8321&destination=10\.\d+,106\.\d+&travelmode=transit$/,
  )

  await card(page, VINHOMES.name).getByRole('button', { name: 'Xem đường đi công cộng' }).click()

  // Chiều về nhà: trạm là điểm đi, nhà là điểm đến.
  const iframe = page.locator('iframe')
  await expect(iframe).toHaveCount(1)
  const src = await iframe.getAttribute('src')
  expect(src?.startsWith('https://www.google.com/maps/embed?origin=mfe&pb=!1m10!4m9!3e3')).toBe(
    true,
  )
  expect(src).toContain('!1d10.8425!2d106.8321')
})

test('journey_NoEligibleTrip_ShowsEmptyStateButKeepsGoogleLink', async ({ page }) => {
  await setup(page, [fromCampusTrip('fb-j-vin-full', VINHOMES, '06:30', { availableSeats: 0 })])
  await openJourney(page)
  await pickHome(page)

  await expect(card(page, VINHOMES.name)).toContainText('Chưa có chuyến F-Bus phù hợp')
  await expect(
    card(page, VINHOMES.name).getByRole('button', { name: 'Xem đường đi công cộng' }),
  ).toBeVisible()
  await expect(
    card(page, VINHOMES.name).getByRole('link', { name: 'Mở trên Google Maps' }),
  ).toBeVisible()
})

test('journey_NoStopHasCoordinates_ShowsExplanation', async ({ page }) => {
  const stopsWithoutCoords = STOPS.map((stop) => ({ ...stop, latitude: null, longitude: null }))
  await setup(page, [], stopsWithoutCoords)
  await openJourney(page)

  await expect(page.getByText('Chưa có trạm nào có tọa độ')).toBeVisible()
  await expect(page.locator('.leaflet-container')).toHaveCount(0)
  await expect(page.getByTestId('journey-stop-card')).toHaveCount(0)
})

test('journey_StopWithoutCoordinates_IsSkipped', async ({ page }) => {
  const stops = STOPS.map((stop) =>
    stop.id === GTVT.id ? { ...stop, latitude: null, longitude: null } : stop,
  )
  await setup(page, [], stops)
  await openJourney(page)
  await pickHome(page)

  // GTVT thiếu tọa độ bị bỏ qua nên KTX thay chỗ làm trạm gần thứ hai.
  await expect(page.getByTestId('journey-stop-card')).toHaveCount(2)
  await expect(card(page, VINHOMES.name)).toBeVisible()
  await expect(card(page, KTX.name)).toBeVisible()
  await expect(page.getByText(GTVT.name)).toHaveCount(0)
})

test('journey_BookTrip_UsesExistingBookingFlowAndShowsFeedback', async ({ page }) => {
  const trips = [fromCampusTrip('trip-book', VINHOMES, '06:30')]
  await setup(page, trips)
  const bodies: Array<{ joinWaitlistIfFull: boolean }> = []
  await page.route('**/api/v1/trips/trip-book/bookings', async (route) => {
    bodies.push(route.request().postDataJSON() as { joinWaitlistIfFull: boolean })
    trips[0].availableSeats = 11
    trips[0].myBooking = { id: 'booking-1', status: 'CONFIRMED', waitlistPosition: null }
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: {
          bookingId: 'booking-1',
          tripId: 'trip-book',
          status: 'CONFIRMED',
          waitlistPosition: null,
          createdAt: `${SERVICE_DATE}T01:00:00Z`,
        },
        message: 'OK',
      }),
    })
  })
  await openJourney(page)
  await pickHome(page)

  await card(page, VINHOMES.name).getByRole('button', { name: 'Đặt chỗ' }).click()
  await expect(page.getByRole('status')).toContainText('Đã có chỗ')
  expect(bodies).toEqual([{ joinWaitlistIfFull: false }])
  await expect(page.getByText('Vé của tôi: Đã có chỗ')).toBeVisible()
})

test('journey_BookTripFull_ShowsVietnameseError', async ({ page }) => {
  await setup(page, [fromCampusTrip('trip-err', VINHOMES, '06:30')])
  await mockApi(page, '/trips/trip-err/bookings', { code: 'TRIP_FULL', message: 'TRIP_FULL' }, 409)
  await openJourney(page)
  await pickHome(page)

  await card(page, VINHOMES.name).getByRole('button', { name: 'Đặt chỗ' }).click()
  await expect(page.getByRole('alert')).toContainText(ERROR_MESSAGES.TRIP_FULL)
})

test('journey_PickedPointFarFromAllStops_ShowsFarHint', async ({ page }) => {
  await setup(page, [])
  await openJourney(page)
  // Thu nhỏ bản đồ (mỗi điểm ảnh ≈ 600 m) rồi bấm góc khung, cách mọi trạm hàng chục km.
  const map = page.locator('.leaflet-container')
  await map.scrollIntoViewIfNeeded()
  for (let i = 0; i < 5; i += 1) {
    await page.locator('.leaflet-control-zoom-out').click()
    await page.waitForTimeout(350)
  }
  const box = await map.boundingBox()
  if (!box) throw new Error('map not visible')
  // Góc trên bên phải: góc trên bên trái có nút phóng to/thu nhỏ của Leaflet.
  await map.click({ position: { x: box.width - 40, y: 40 } })

  await expect(page.getByTestId('journey-stop-card')).toHaveCount(2)
  await expect(page.getByText('Điểm này khá xa các trạm')).toBeVisible()
})

test('journey_StudentNavigation_HasJourneyLink', async ({ page }) => {
  await setup(page, [])
  await page.goto('/trips')
  await page.getByRole('link', { name: 'Gợi ý hành trình' }).click()
  await expect(page).toHaveURL(/\/journey$/)
  await expect(page.getByRole('heading', { name: 'Gợi ý hành trình' })).toBeVisible()
})
