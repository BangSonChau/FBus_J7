import { Link } from 'react-router-dom'
import { ShieldAlert } from 'lucide-react'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { ROLE_HOME_PATH } from '@/features/auth/types'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { getErrorMessage } from '@/shared/errorMessages'

export function ForbiddenPage() {
  const { user } = useAuth()
  const homePath = user ? ROLE_HOME_PATH[user.role] : '/login'

  return (
    <div className="flex min-h-svh items-center justify-center bg-background px-5 py-12">
      <div className="mx-auto flex w-full max-w-sm flex-col items-center space-y-5 text-center">
        <div className="flex size-14 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
          <ShieldAlert className="size-6" />
        </div>

        <div className="space-y-2">
          <Badge variant="destructive">403 · FORBIDDEN_ROLE</Badge>
          <h1 className="text-xl font-semibold tracking-tight text-foreground">
            Bạn không vào được mục này
          </h1>
          <p className="text-sm leading-relaxed text-muted-foreground">
            {getErrorMessage('FORBIDDEN_ROLE')}
          </p>
        </div>

        <Button asChild size="lg" className="w-full max-w-56">
          <Link to={homePath}>Quay về trang chính</Link>
        </Button>
      </div>
    </div>
  )
}
