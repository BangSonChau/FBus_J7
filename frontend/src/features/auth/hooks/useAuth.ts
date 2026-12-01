import { useCallback, useSyncExternalStore } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { authStore } from '../store'

export function useAuth() {
  const queryClient = useQueryClient()
  const session = useSyncExternalStore(
    authStore.subscribe,
    () => authStore.getSession(),
    () => null,
  )

  const logout = useCallback(() => {
    authStore.clearSession()
    queryClient.clear()
  }, [queryClient])

  return {
    session,
    user: session?.user ?? null,
    isAuthenticated: session !== null,
    logout,
  }
}
