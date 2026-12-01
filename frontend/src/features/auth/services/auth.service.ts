import { api, unwrapApiResponse } from '@/api/client'
import type { AuthSession } from '../types'

export const authService = {
  async loginWithGoogle(idToken: string): Promise<AuthSession> {
    const result = await api.POST('/api/v1/auth/google', {
      body: { idToken },
    })
    return unwrapApiResponse<AuthSession>(result)
  },

  async devLogin(email: string): Promise<AuthSession> {
    const result = await api.POST('/api/v1/auth/dev-login', {
      body: { email },
    })
    return unwrapApiResponse<AuthSession>(result)
  },
}
