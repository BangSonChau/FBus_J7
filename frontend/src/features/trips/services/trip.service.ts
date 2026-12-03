import { api, unwrapApiResponse } from '@/api/client'
import type { components } from '@/api/schema'
import { ApiError } from '@/shared/errorMessages'
import {
  isBookingStatus,
  isTripDirection,
  isTripStatus,
  type CreateBookingResult,
  type CreateTripInput,
  type MyTripBooking,
  type StopItem,
  type TripSearchFilters,
  type TripSummary,
  type TripVehicle,
} from '../types'

interface RawMyTripBooking {
  id: string
  status: unknown
  waitlistPosition: number | string | null
}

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
  vehicle?: TripVehicle | null
  capacity: number | string
  availableSeats: number | string
  waitlistCount: number | string
  status: unknown
  myBooking?: RawMyTripBooking | null
}

interface RawCreateBookingResponse {
  bookingId: string
  tripId: string
  status: unknown
  waitlistPosition: number | string | null
  createdAt: string
}

function toMyTripBooking(raw: RawMyTripBooking | null | undefined): MyTripBooking | null {
  if (!raw) return null
  if (!isBookingStatus(raw.status)) {
    throw new ApiError('INTERNAL_ERROR', 500)
  }
  return {
    id: raw.id,
    status: raw.status,
    waitlistPosition: raw.waitlistPosition === null ? null : Number(raw.waitlistPosition),
  }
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
    vehicle: raw.vehicle ?? null,
    capacity: Number(raw.capacity),
    availableSeats: Number(raw.availableSeats),
    waitlistCount: Number(raw.waitlistCount),
    status: raw.status,
    myBooking: toMyTripBooking(raw.myBooking),
  }
}

export const tripService = {
  async getActiveStops(): Promise<StopItem[]> {
    const result = await api.GET('/api/v1/stops')
    return unwrapApiResponse<StopItem[]>(result)
  },

  async searchTrips(filters: TripSearchFilters): Promise<TripSummary[]> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const query = {
      Date: filters.date,
      Direction: filters.direction as unknown as number | undefined,
      OriginStopId: filters.originStopId,
      DestinationStopId: filters.destinationStopId,
      SlotKey: filters.slotKey,
    }
    const result = await api.GET('/api/v1/trips', {
      params: { query },
    })
    return unwrapApiResponse<RawTripSummary[]>(result).map(toTripSummary)
  },

  async getTripsByDate(date: string): Promise<TripSummary[]> {
    return this.searchTrips({ date })
  },

  async createTrip(input: CreateTripInput): Promise<TripSummary> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const body = input as unknown as components['schemas']['CreateTripRequest']
    const result = await api.POST('/api/v1/admin/trips', { body })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },

  async rescheduleTrip(
    tripId: string,
    departureTime: string,
    reason: string,
  ): Promise<TripSummary> {
    const result = await api.PATCH('/api/v1/admin/trips/{tripId}', {
      params: { path: { tripId } },
      body: { departureTime, reason },
    })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },

  async cancelTrip(tripId: string, reason: string): Promise<TripSummary> {
    const result = await api.POST('/api/v1/admin/trips/{tripId}/cancel', {
      params: { path: { tripId } },
      body: { reason },
    })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },

  async bookTrip(tripId: string, joinWaitlistIfFull: boolean): Promise<CreateBookingResult> {
    const result = await api.POST('/api/v1/trips/{tripId}/bookings', {
      params: { path: { tripId } },
      body: { joinWaitlistIfFull },
    })
    const raw = unwrapApiResponse<RawCreateBookingResponse>(result)
    if (!isBookingStatus(raw.status)) {
      throw new ApiError('INTERNAL_ERROR', 500)
    }
    return {
      bookingId: raw.bookingId,
      tripId: raw.tripId,
      status: raw.status,
      waitlistPosition: raw.waitlistPosition === null ? null : Number(raw.waitlistPosition),
      createdAt: raw.createdAt,
    }
  },
}
