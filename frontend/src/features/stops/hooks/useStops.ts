import { useQuery } from '@tanstack/react-query'
import { stopService } from '../services/stop.service'

export const STOP_QUERY_KEYS = {
  all: ['stops'] as const,
  list: (includeInactive: boolean) => ['stops', { includeInactive }] as const,
}

export function useStops(includeInactive = false) {
  return useQuery({
    queryKey: STOP_QUERY_KEYS.list(includeInactive),
    queryFn: () => stopService.getStops(includeInactive),
  })
}
