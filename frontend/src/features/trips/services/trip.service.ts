import { api, unwrapApiResponse } from '@/api/client'
import type { components } from '@/api/schema'
import { ApiError } from '@/shared/errorMessages'
import {
  isTripDirection,
  isTripStatus,
  type CreateTripInput,
  type StopItem,
  type TripSummary,
} from '../types'

interface RawTripSummary {
  id: string
  tripCode: string
  serviceDate: string
  slotKey: string
  direction: unknown
  originStop: { id: string; code: string; name: string }
  destinationStop: { id: string; code: string; name: string }
  departureTime: string
  vehicleLabel: string | null
  capacity: number | string
  availableSeats: number | string
  waitlistCount: number | string
  status: unknown
}

function toTripSummary(raw: RawTripSummary): TripSummary {
  if (!isTripDirection(raw.direction) || !isTripStatus(raw.status)) {
    throw new ApiError('INTERNAL_ERROR', 500)
  }

  return {
    id: raw.id,
    tripCode: raw.tripCode,
    serviceDate: raw.serviceDate,
    slotKey: raw.slotKey,
    direction: raw.direction,
    originStop: raw.originStop,
    destinationStop: raw.destinationStop,
    departureTime: raw.departureTime,
    vehicleLabel: raw.vehicleLabel,
    capacity: Number(raw.capacity),
    availableSeats: Number(raw.availableSeats),
    waitlistCount: Number(raw.waitlistCount),
    status: raw.status,
  }
}

export const tripService = {
  async getActiveStops(): Promise<StopItem[]> {
    const result = await api.GET('/api/v1/stops')
    return unwrapApiResponse<StopItem[]>(result)
  },

  async getTripsByDate(date: string): Promise<TripSummary[]> {
    const result = await api.GET('/api/v1/trips', {
      params: { query: { Date: date } },
    })
    return unwrapApiResponse<RawTripSummary[]>(result).map(toTripSummary)
  },

  async createTrip(input: CreateTripInput): Promise<TripSummary> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const body = input as unknown as components['schemas']['CreateTripRequest']
    const result = await api.POST('/api/v1/admin/trips', { body })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },
}
