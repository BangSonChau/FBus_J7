import { api, unwrapApiResponse } from '@/api/client'
import type { components } from '@/api/schema'
import { ApiError, extractApiError } from '@/shared/errorMessages'
import {
  isBookingStatus,
  isTripDirection,
  isTripStatus,
  type CreateBookingResult,
  type CreateTripInput,
  type MyTripBooking,
  type StopItem,
  type StopRoute,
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
  estimatedArrivalTime?: string | null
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
    estimatedArrivalTime: raw.estimatedArrivalTime ?? null,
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

  async getStopRoutes(): Promise<StopRoute[]> {
    const result = await api.GET('/api/v1/stops/routes' as never)
    return unwrapApiResponse<StopRoute[]>(result)
  },

  async searchTrips(filters: TripSearchFilters): Promise<TripSummary[]> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const query = {
      Date: filters.date,
      Direction: filters.direction as unknown as number | undefined,
      OriginStopId: filters.originStopId,
      DestinationStopId: filters.destinationStopId,
      SlotKey: filters.slotKey,
      IncludeDraft: filters.includeDraft ? true : undefined,
    }
    const result = await api.GET('/api/v1/trips', {
      params: { query },
    })
    return unwrapApiResponse<RawTripSummary[]>(result).map(toTripSummary)
  },

  async getTripsByDate(date: string, includeDraft = false): Promise<TripSummary[]> {
    return this.searchTrips({ date, includeDraft })
  },

  async createTrip(input: CreateTripInput): Promise<TripSummary> {
    // Runtime dùng JsonStringEnumConverter (string enum), còn OpenAPI .NET 10 sinh type number cho enum.
    const body = input as unknown as components['schemas']['CreateTripRequest']
    const result = await api.POST('/api/v1/admin/trips', { body })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },

  async updateDraftTrip(tripId: string, input: CreateTripInput): Promise<TripSummary> {
    const body = input as unknown as components['schemas']['CreateTripRequest']
    const result = await api.PUT('/api/v1/admin/trips/{tripId}', {
      params: { path: { tripId } },
      body,
    })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },

  async deleteDraftTrip(tripId: string): Promise<void> {
    // 204 No Content: không có envelope để bóc, chỉ cần kiểm tra lỗi.
    const result = await api.DELETE('/api/v1/admin/trips/{tripId}', {
      params: { path: { tripId } },
    })
    if (result.error !== undefined || !result.response.ok) {
      throw extractApiError(result.error, result.response.status)
    }
  },

  async publishTrip(tripId: string): Promise<TripSummary> {
    const result = await api.POST('/api/v1/admin/trips/{tripId}/publish', {
      params: { path: { tripId } },
    })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },

  async publishDay(serviceDate: string): Promise<{ publishedCount: number }> {
    const result = await api.POST('/api/v1/admin/trips/publish-day', { body: { serviceDate } })
    const raw = unwrapApiResponse<{ publishedCount: number | string }>(result)
    return { publishedCount: Number(raw.publishedCount) }
  },

  async rescheduleTrip(
    tripId: string,
    payload: { departureTime?: string; capacity?: number; reason?: string },
  ): Promise<TripSummary> {
    const result = await api.PATCH('/api/v1/admin/trips/{tripId}', {
      params: { path: { tripId } },
      body: payload,
    })
    return toTripSummary(unwrapApiResponse<RawTripSummary>(result))
  },

  async changeTripVehicle(tripId: string, vehicleId: string, reason: string): Promise<TripSummary> {
    const result = await api.PATCH('/api/v1/admin/trips/{tripId}/vehicle', {
      params: { path: { tripId } },
      body: { vehicleId, reason },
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
