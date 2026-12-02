import { GoogleOAuthProvider } from '@react-oauth/google'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { BrowserRouter } from 'react-router-dom'
import { ApiError } from '@/shared/errorMessages'

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // Lỗi 4xx (404, 401, 409…) gọi lại vẫn sai ⇒ chỉ thử lại 1 lần khi lỗi mạng/5xx.
      retry: (failureCount, error) =>
        failureCount < 1 && !(error instanceof ApiError && error.status < 500),
      refetchOnWindowFocus: false,
    },
  },
})

const googleClientId = import.meta.env.VITE_GOOGLE_CLIENT_ID?.trim()

// Mọi provider toàn app (React Query, Google OAuth, Router…) bọc ở đây.
export function Providers({ children }: { children: ReactNode }) {
  const tree = (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>{children}</BrowserRouter>
    </QueryClientProvider>
  )

  if (!googleClientId) {
    return tree
  }

  return <GoogleOAuthProvider clientId={googleClientId}>{tree}</GoogleOAuthProvider>
}
