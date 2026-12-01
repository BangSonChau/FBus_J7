import { Link } from 'react-router-dom'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { ROLE_HOME_PATH } from '@/features/auth/types'
import { FBusLogo } from '@/shared/components/FBusLogo'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'

export function NotFoundPage() {
  const { user } = useAuth()
  const homePath = user ? ROLE_HOME_PATH[user.role] : '/login'

  return (
    <div className="flex min-h-svh items-center justify-center bg-background px-5 py-12">
      <div className="mx-auto flex w-full max-w-sm flex-col items-center space-y-5 text-center">
        <FBusLogo size="lg" />

        <div className="space-y-2">
          <Badge variant="outline">404</Badge>
          <h1 className="text-xl font-semibold tracking-tight text-foreground">
            Không tìm thấy trang này
          </h1>
          <p className="text-sm leading-relaxed text-muted-foreground">
            Đường dẫn có thể đã thay đổi hoặc không tồn tại trên hệ thống F-BUS.
          </p>
        </div>

        <Button asChild size="lg" className="w-full max-w-56">
          <Link to={homePath}>Về trang chính</Link>
        </Button>
      </div>
    </div>
  )
}
