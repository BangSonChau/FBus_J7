import { useQuery } from '@tanstack/react-query'
import { bookingsService } from '../services/bookings.service'
import type { StatusGroup } from '../types'

export function useMyBookings(statusGroup: StatusGroup) {
  return useQuery({
    queryKey: ['bookings', 'my', statusGroup],
    queryFn: () => bookingsService.getMyBookings(statusGroup),
  })
}
