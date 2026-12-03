import { useQuery } from '@tanstack/react-query'
import { stopService } from '../services/stop.service'
import { STOP_QUERY_KEYS } from './useStops'

export function useStopRoutes() {
  return useQuery({
    queryKey: STOP_QUERY_KEYS.routes,
    queryFn: () => stopService.getStopRoutes(),
  })
}
