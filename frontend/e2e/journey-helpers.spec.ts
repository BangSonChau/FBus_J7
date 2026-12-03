import { expect, test } from '@playwright/test'
import {
  buildTransitEmbedUrl,
  buildTransitLink,
  FAR_FROM_STOPS_KM,
  haversineKm,
  isFarFromStops,
  JOURNEY_STOP_COUNT,
  nearestStops,
  pickJourneyTrip,
  toVnDate,
} from '../src/features/trips/journey'
import type { TripSummary } from '../src/features/trips/types'

const CAMPUS = { latitude: 10.8411, longitude: 106.8098 }
const VINHOMES = { latitude: 10.8425, longitude: 106.8321 }
const GTVT = { latitude: 10.85, longitude: 106.84 }
const KTX = { latitude: 10.878, longitude: 106.806 }

const NOW = new Date('2026-12-05T00:00:00Z')

function trip(overrides: Partial<TripSummary> & { id: string; departureTime: string }): TripSummary {
  return {
    tripCode: overrides.id,
    serviceDate: overrides.departureTime.slice(0, 10),
    slotKey: 'SLOT_1_MORNING',
    direction: 'FROM_CAMPUS',
    originStop: { id: 's-campus', code: 'FPTU_HCM', name: 'FPT' },
    destinationStop: { id: 's-vin', code: 'VINHOMES', name: 'Vinhomes' },
    vehicleLabel: null,
    capacity: 45,
    availableSeats: 10,
    waitlistCount: 0,
    status: 'OPEN',
    myBooking: null,
    ...overrides,
  }
}

test('constants match the spec', () => {
  expect(JOURNEY_STOP_COUNT).toBe(2)
  expect(FAR_FROM_STOPS_KM).toBe(25)
})

test('haversineKm_CampusToVinhomes_AboutTwoPointFourKm', () => {
  expect(haversineKm(CAMPUS, VINHOMES)).toBeCloseTo(2.44, 1)
  expect(haversineKm(CAMPUS, CAMPUS)).toBe(0)
})

test('nearestStops_ThreeStops_ReturnsTwoNearestAscending', () => {
  const stops = [
    { id: 'ktx', ...KTX },
    { id: 'vin', ...VINHOMES },
    { id: 'gtvt', ...GTVT },
  ]
  const result = nearestStops(VINHOMES, stops)
  expect(result.map((r) => r.stop.id)).toEqual(['vin', 'gtvt'])
  expect(result[0].distanceKm).toBe(0)
  expect(result[1].distanceKm).toBeGreaterThan(result[0].distanceKm)
})

test('nearestStops_FewerStopsThanCount_ReturnsAll', () => {
  expect(nearestStops(VINHOMES, [{ id: 'vin', ...VINHOMES }])).toHaveLength(1)
})

test('nearestStops_NoStops_ReturnsEmpty', () => {
  expect(nearestStops(VINHOMES, [])).toEqual([])
})

test('isFarFromStops_Threshold', () => {
  expect(isFarFromStops(25)).toBe(false)
  expect(isFarFromStops(25.01)).toBe(true)
})

test('toVnDate_SevenThirtyVietnam_IsZeroThirtyUtc', () => {
  expect(toVnDate('2026-12-05', '07:30').toISOString()).toBe('2026-12-05T00:30:00.000Z')
})

test('pickJourneyTrip_PicksEarliestEligibleTrip', () => {
  const notBefore = toVnDate('2026-12-06', '00:00')
  const picked = pickJourneyTrip(
    [
      trip({ id: 'late', departureTime: '2026-12-06T09:00:00+07:00' }),
      trip({ id: 'early', departureTime: '2026-12-06T06:00:00+07:00' }),
    ],
    NOW,
    notBefore,
  )
  expect(picked?.id).toBe('early')
})

test('pickJourneyTrip_SkipsFullLockedAndCancelledTrips', () => {
  const notBefore = toVnDate('2026-12-06', '00:00')
  const picked = pickJourneyTrip(
    [
      trip({ id: 'full', departureTime: '2026-12-06T05:00:00+07:00', availableSeats: 0 }),
      trip({ id: 'locked', departureTime: '2026-12-06T05:30:00+07:00', status: 'LOCKED' }),
      trip({ id: 'cancelled', departureTime: '2026-12-06T05:45:00+07:00', status: 'CANCELLED' }),
      trip({ id: 'ok', departureTime: '2026-12-06T08:00:00+07:00' }),
    ],
    NOW,
    notBefore,
  )
  expect(picked?.id).toBe('ok')
})

test('pickJourneyTrip_SkipsTripWithinTwelveHoursOfDeparture', () => {
  const notBefore = toVnDate('2026-12-05', '00:00')
  const picked = pickJourneyTrip(
    [
      // 08:00 VN = 01:00Z, T-12h là 13:00Z hôm trước, đã qua so với NOW.
      trip({ id: 'too-soon', departureTime: '2026-12-05T08:00:00+07:00' }),
      trip({ id: 'next-day', departureTime: '2026-12-06T06:00:00+07:00' }),
    ],
    NOW,
    notBefore,
  )
  expect(picked?.id).toBe('next-day')
})

test('pickJourneyTrip_RespectsNotBefore', () => {
  const picked = pickJourneyTrip(
    [
      trip({ id: 'six', departureTime: '2026-12-06T06:00:00+07:00' }),
      trip({ id: 'seven', departureTime: '2026-12-06T07:00:00+07:00' }),
    ],
    NOW,
    toVnDate('2026-12-06', '06:30'),
  )
  expect(picked?.id).toBe('seven')
})

test('pickJourneyTrip_NoEligibleTrip_ReturnsNull', () => {
  const notBefore = toVnDate('2026-12-06', '00:00')
  expect(
    pickJourneyTrip(
      [trip({ id: 'full', departureTime: '2026-12-06T06:00:00+07:00', availableSeats: 0 })],
      NOW,
      notBefore,
    ),
  ).toBeNull()
  expect(pickJourneyTrip([], NOW, notBefore)).toBeNull()
})

test('buildTransitEmbedUrl_Exact', () => {
  expect(
    buildTransitEmbedUrl(
      { latitude: 10.8411, longitude: 106.8099 },
      { latitude: 10.7769, longitude: 106.7009 },
    ),
  ).toBe(
    'https://www.google.com/maps/embed?origin=mfe&pb=!1m10!4m9!3e3!4m3!3m2!1d10.8411!2d106.8099!4m3!3m2!1d10.7769!2d106.7009',
  )
})

test('buildTransitLink_Exact', () => {
  expect(
    buildTransitLink(
      { latitude: 10.8411, longitude: 106.8099 },
      { latitude: 10.7769, longitude: 106.7009 },
    ),
  ).toBe(
    'https://www.google.com/maps/dir/?api=1&origin=10.8411,106.8099&destination=10.7769,106.7009&travelmode=transit',
  )
})

test('buildTransitUrls_LongCoordinates_RoundedToSixDecimals', () => {
  const a = { latitude: 10.123456789, longitude: 106.987654321 }
  const b = { latitude: 10.5, longitude: 106.5 }
  expect(buildTransitEmbedUrl(a, b)).toContain('!1d10.123457!2d106.987654')
  expect(buildTransitLink(a, b)).toContain('origin=10.123457,106.987654')
})
