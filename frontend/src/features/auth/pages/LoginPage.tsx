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

const AMBIENT_LEAVES = [
  { left: '12%', delay: '0s', duration: '14s', color: 'bg-emerald-300/80', size: 'size-1.5' },
  { left: '24%', delay: '-4s', duration: '17s', color: 'bg-lime-200/80', size: 'size-1' },
  { left: '38%', delay: '-9s', duration: '15s', color: 'bg-amber-200/85', size: 'size-1.5' },
  { left: '54%', delay: '-2s', duration: '19s', color: 'bg-emerald-200/75', size: 'size-1' },
  { left: '68%', delay: '-11s', duration: '16s', color: 'bg-amber-100/90', size: 'size-1.5' },
  { left: '81%', delay: '-6s', duration: '13s', color: 'bg-emerald-300/80', size: 'size-1.5' },
  { left: '92%', delay: '-13s', duration: '18s', color: 'bg-lime-200/75', size: 'size-1' },
  { left: '46%', delay: '-7s', duration: '21s', color: 'bg-white/75', size: 'size-1' },
] as const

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
    <main className="relative flex min-h-svh flex-col items-center justify-center overflow-hidden px-5 py-10">
      <div
        aria-hidden="true"
        className="pointer-events-none fixed inset-0 bg-cover bg-center bg-no-repeat"
        style={{ backgroundImage: "url('/images/login-bg.jpg')" }}
      />
      <div
        aria-hidden="true"
        className="pointer-events-none fixed inset-0 bg-gradient-to-b from-sky-100/25 via-white/15 to-amber-50/30"
      />

      {/* Ánh đèn ấm nhẹ + lá/nắng pixel rơi chậm tạo cảm giác chill như GIF */}
      <div aria-hidden="true" className="pointer-events-none fixed inset-0 overflow-hidden">
        <div className="absolute bottom-[30%] left-[20%] size-24 rounded-full bg-amber-300/35 blur-xl motion-reduce:hidden animate-[fbus-lamp-glow_4.5s_ease-in-out_infinite]" />
        {AMBIENT_LEAVES.map((leaf, index) => (
          <span
            key={index}
            className={`absolute top-0 ${leaf.size} ${leaf.color} motion-reduce:hidden animate-[fbus-leaf-fall_16s_linear_infinite]`}
            style={{
              left: leaf.left,
              animationDelay: leaf.delay,
              animationDuration: leaf.duration,
            }}
          />
        ))}
      </div>

      <div className="relative z-10 w-full max-w-sm space-y-4 rounded-3xl border border-white/80 bg-white/82 p-5 shadow-xl shadow-slate-900/10 backdrop-blur-md sm:p-6">
        <div className="flex flex-col items-center space-y-2.5 text-center">
          <FBusLogo size="lg" className="shadow-md shadow-primary/25" />
          <div className="space-y-1">
            <span className="inline-flex items-center rounded-full bg-primary/12 px-3 py-0.5 text-xs font-medium text-primary">
              FPTU Shuttle Bus · TP.HCM
            </span>
            <h1 className="text-2xl font-semibold tracking-tight text-foreground">F-BUS</h1>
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

        <div className="space-y-2.5 rounded-2xl border border-border/70 bg-card/90 p-4 shadow-xs">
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

          <p className="text-center text-xs text-muted-foreground">Sinh viên đăng nhập ở đây</p>
        </div>

        {import.meta.env.DEV && <DevLoginPanel isPending={isPending} onSubmit={handleDevSubmit} />}
      </div>
    </main>
  )
}
