import { GoogleLogin } from '@react-oauth/google'
import { AlertCircle } from 'lucide-react'

interface GoogleLoginButtonProps {
  disabled?: boolean
  onCredential: (idToken: string) => void
  onError: () => void
}

const googleClientId = import.meta.env.VITE_GOOGLE_CLIENT_ID?.trim()

export function GoogleLoginButton({
  disabled = false,
  onCredential,
  onError,
}: GoogleLoginButtonProps) {
  if (!googleClientId) {
    return (
      <div
        role="alert"
        className="flex items-start gap-2 rounded-lg border border-destructive/30 bg-destructive/10 p-3 text-sm text-destructive"
      >
        <AlertCircle className="mt-0.5 size-4 shrink-0" />
        <p>
          Chưa cấu hình <code className="font-mono text-xs">VITE_GOOGLE_CLIENT_ID</code> trong{' '}
          <code className="font-mono text-xs">frontend/.env</code>.
        </p>
      </div>
    )
  }

  return (
    <div
      className={
        disabled ? 'pointer-events-none flex justify-center opacity-60' : 'flex justify-center'
      }
    >
      <GoogleLogin
        onSuccess={(response) => {
          if (response.credential) {
            onCredential(response.credential)
          } else {
            onError()
          }
        }}
        onError={onError}
        shape="rectangular"
        size="large"
        text="signin_with"
        theme="outline"
        width="320"
      />
    </div>
  )
}
