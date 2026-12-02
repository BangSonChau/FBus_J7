import { useState } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { AlertCircle, Loader2 } from 'lucide-react'
import { FBusLogo } from '@/shared/components/FBusLogo'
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
    <main className="flex min-h-svh flex-col items-center justify-center bg-gradient-to-br from-orange-50/70 via-background to-amber-50/45 px-5 py-10">
      <div className="w-full max-w-sm space-y-6">
        <div className="flex flex-col items-center space-y-3 text-center">
          <FBusLogo size="lg" className="shadow-md shadow-primary/20" />
          <div className="space-y-1.5">
            <span className="inline-flex items-center rounded-full bg-primary/10 px-3 py-0.5 text-xs font-medium text-primary">
              FPTU Shuttle Bus · TP.HCM
            </span>
            <h1 className="text-2xl font-semibold tracking-tight text-foreground">F-BUS</h1>
            <p className="text-sm text-muted-foreground">
              Đăng nhập bằng tài khoản Google để tiếp tục
            </p>
          </div>
        </div>

        {errorMessage && (
          <div
            role="alert"
            className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-3.5 py-3 text-sm text-destructive"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" />
            <span>{errorMessage}</span>
          </div>
        )}

        <div className="space-y-4 rounded-2xl border border-border/80 bg-card p-6 shadow-xs">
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

          <p className="text-center text-xs leading-relaxed text-muted-foreground">
            Tài khoản mới đăng nhập lần đầu sẽ tự động là <strong>Sinh viên</strong>.
          </p>
        </div>

        {import.meta.env.DEV && <DevLoginPanel isPending={isPending} onSubmit={handleDevSubmit} />}

        <p className="text-center text-xs text-muted-foreground">
          Xe bus tuyến cố định · Đại học FPT TP.HCM
        </p>
      </div>
    </main>
  )
}
