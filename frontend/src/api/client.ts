import createClient, { type Middleware } from 'openapi-fetch'
import type { paths } from './schema'
import { authStore } from '@/features/auth/store'
import { ApiError, extractApiError } from '@/shared/errorMessages'

interface ApiEnvelope<T> {
  success: boolean
  data: T
  message?: string
}

const PUBLIC_AUTH_PATHS = ['/api/v1/auth/google', '/api/v1/auth/dev-login']

type UnauthorizedHandler = () => void

let onUnauthorizedHandler: UnauthorizedHandler | null = null

export function setUnauthorizedHandler(handler: UnauthorizedHandler | null): void {
  onUnauthorizedHandler = handler
}

const authMiddleware: Middleware = {
  onRequest({ request }) {
    const token = authStore.getAccessToken()
    if (token) {
      request.headers.set('Authorization', `Bearer ${token}`)
    }
    return request
  },

  onResponse({ request, response }) {
    if (response.status === 401) {
      const url = new URL(request.url, window.location.origin)
      const isPublicAuthCall = PUBLIC_AUTH_PATHS.some((path) => url.pathname.endsWith(path))
      if (!isPublicAuthCall) {
        authStore.clearSession()
        onUnauthorizedHandler?.()
      }
    }
    return response
  },
}

/**
 * Client gọi API duy nhất của frontend — kiểu dữ liệu lấy trực tiếp từ `src/api/schema.d.ts` (sinh bằng `npm run gen:api`).
 * Dev: Vite proxy chuyển /api tới backend (vite.config.ts). Khác origin: đặt VITE_API_BASE_URL.
 */
export const api = createClient<paths>({
  baseUrl: import.meta.env.VITE_API_BASE_URL ?? '',
})

api.use(authMiddleware)

/**
 * Bóc dữ liệu từ envelope `{ success, data }` của backend; nếu lỗi thì ném `ApiError` theo `error.code`.
 */
export function unwrapApiResponse<T>(result: {
  data?: unknown
  error?: unknown
  response: Response
}): T {
  if (result.error !== undefined || !result.response.ok) {
    throw extractApiError(result.error, result.response.status)
  }

  const envelope = result.data as Partial<ApiEnvelope<T>> | undefined
  if (
    !envelope ||
    envelope.success === false ||
    envelope.data === undefined ||
    envelope.data === null
  ) {
    throw new ApiError('INTERNAL_ERROR', result.response.status)
  }

  return envelope.data
}
