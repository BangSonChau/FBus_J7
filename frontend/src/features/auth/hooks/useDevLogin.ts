import { useMutation } from '@tanstack/react-query'
import { authService } from '../services/auth.service'
import { authStore } from '../store'

export function useDevLogin() {
  return useMutation({
    mutationFn: (email: string) => authService.devLogin(email),
    onSuccess: (session) => {
      authStore.setSession(session)
    },
  })
}
