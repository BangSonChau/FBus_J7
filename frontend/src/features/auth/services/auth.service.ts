import { api, unwrapApiResponse } from '@/api/client'
import { ApiError } from '@/shared/errorMessages'
import { isUserRole, type AuthSession } from '../types'

interface RawAuthResponse {
  accessToken: string
  expiresAt: string
  user: {
    id: string
    fullName: string
    email: string
    role: unknown
  }
}

function toAuthSession(raw: RawAuthResponse): AuthSession {
  if (!isUserRole(raw.user.role)) {
    throw new ApiError('INTERNAL_ERROR', 500)
  }

  return {
    accessToken: raw.accessToken,
    expiresAt: raw.expiresAt,
    user: {
      id: raw.user.id,
      fullName: raw.user.fullName,
      email: raw.user.email,
      role: raw.user.role,
    },
  }
}

export const authService = {
  async loginWithGoogle(idToken: string): Promise<AuthSession> {
    const result = await api.POST('/api/v1/auth/google', {
      body: { idToken },
    })
    return toAuthSession(unwrapApiResponse<RawAuthResponse>(result))
  },

  async devLogin(email: string): Promise<AuthSession> {
    const result = await api.POST('/api/v1/auth/dev-login', {
      body: { email },
    })
    return toAuthSession(unwrapApiResponse<RawAuthResponse>(result))
  },
}
