import { useMutation } from '@tanstack/react-query'
import { authService } from '../services/auth.service'
import { authStore } from '../store'

export function useGoogleLogin() {
  return useMutation({
    mutationFn: (idToken: string) => authService.loginWithGoogle(idToken),
    onSuccess: (session) => {
      authStore.setSession(session)
    },
  })
}
