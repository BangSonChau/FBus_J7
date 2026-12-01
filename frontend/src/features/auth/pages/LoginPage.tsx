import { useState } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { AlertCircle, Bus, Loader2 } from 'lucide-react'
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/shared/components/ui/card'
import { getErrorMessage } from '@/shared/errorMessages'
import { DevLoginPanel } from '../components/DevLoginPanel'
import { GoogleLoginButton } from '../components/GoogleLoginButton'
import { useDevLogin } from '../hooks/useDevLogin'
import { useGoogleLogin } from '../hooks/useGoogleLogin'
import { ROLE_HOME_PATH, type AuthSession } from '../types'

interface LocationState {
  from?: string
}

export function LoginPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const [searchParams] = useSearchParams()
  const [googleClientError, setGoogleClientError] = useState(false)

  const googleLogin = useGoogleLogin()
  const devLogin = useDevLogin()

  const isPending = googleLogin.isPending || devLogin.isPending
  const sessionExpired = searchParams.get('reason') === 'unauthorized'

  function handleLoginSuccess(session: AuthSession) {
    const state = location.state as LocationState | null
    const destination =
      state?.from && state.from !== '/login' ? state.from : ROLE_HOME_PATH[session.user.role]
    void navigate(destination, { replace: true })
  }

  function handleGoogleCredential(idToken: string) {
    setGoogleClientError(false)
    googleLogin.mutate(idToken, { onSuccess: handleLoginSuccess })
  }

  function handleDevSubmit(email: string) {
    setGoogleClientError(false)
    devLogin.mutate(email, { onSuccess: handleLoginSuccess })
  }

  const activeError = googleLogin.error ?? devLogin.error
  const errorMessage = activeError
    ? getErrorMessage(activeError)
    : googleClientError
      ? getErrorMessage('UNAUTHORIZED')
      : sessionExpired
        ? getErrorMessage('UNAUTHORIZED')
        : null

  return (
    <div className="flex min-h-svh flex-col items-center justify-center bg-muted/30 px-4 py-8">
      <div className="w-full max-w-md space-y-6">
        <div className="flex flex-col items-center gap-2 text-center">
          <div className="flex size-12 items-center justify-center rounded-xl bg-primary text-primary-foreground shadow-sm">
            <Bus className="size-6" />
          </div>
          <h1 className="text-2xl font-semibold tracking-tight">F-BUS</h1>
          <p className="text-sm text-muted-foreground">
            Hệ thống đăng ký chỗ xe bus Đại học FPT TP.HCM
          </p>
        </div>

        <Card>
          <CardHeader className="text-center">
            <CardTitle>Đăng nhập hệ thống</CardTitle>
            <CardDescription>
              Sử dụng tài khoản Google để tra cứu chuyến và đặt chỗ xe bus.
            </CardDescription>
          </CardHeader>

          <CardContent className="space-y-4">
            {errorMessage && (
              <div
                role="alert"
                className="flex items-start gap-2 rounded-lg border border-destructive/30 bg-destructive/10 p-3 text-sm text-destructive"
              >
                <AlertCircle className="mt-0.5 size-4 shrink-0" />
                <span>{errorMessage}</span>
              </div>
            )}

            <div className="space-y-2">
              <GoogleLoginButton
                disabled={isPending}
                onCredential={handleGoogleCredential}
                onError={() => setGoogleClientError(true)}
              />
              {googleLogin.isPending && (
                <p className="flex items-center justify-center gap-1.5 text-xs text-muted-foreground">
                  <Loader2 className="size-3.5 animate-spin" />
                  Đang xác thực tài khoản Google...
                </p>
              )}
            </div>

            {import.meta.env.DEV && (
              <>
                <div className="relative py-1">
                  <div className="absolute inset-0 flex items-center">
                    <span className="w-full border-t border-border" />
                  </div>
                  <div className="relative flex justify-center text-xs uppercase">
                    <span className="bg-card px-2 text-muted-foreground">hoặc</span>
                  </div>
                </div>
                <DevLoginPanel isPending={isPending} onSubmit={handleDevSubmit} />
              </>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
