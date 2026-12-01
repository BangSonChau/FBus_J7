import { Link } from 'react-router-dom'
import { ShieldAlert } from 'lucide-react'
import { useAuth } from '@/features/auth/hooks/useAuth'
import { ROLE_HOME_PATH } from '@/features/auth/types'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/shared/components/ui/card'
import { getErrorMessage } from '@/shared/errorMessages'

export function ForbiddenPage() {
  const { user } = useAuth()
  const homePath = user ? ROLE_HOME_PATH[user.role] : '/login'

  return (
    <div className="flex min-h-[70svh] items-center justify-center px-4 py-8">
      <Card className="w-full max-w-md text-center">
        <CardHeader className="items-center space-y-2">
          <div className="flex size-12 items-center justify-center rounded-full bg-destructive/10 text-destructive">
            <ShieldAlert className="size-6" />
          </div>
          <Badge variant="destructive">403 · FORBIDDEN_ROLE</Badge>
          <CardTitle>Không có quyền truy cập</CardTitle>
          <CardDescription>{getErrorMessage('FORBIDDEN_ROLE')}</CardDescription>
        </CardHeader>
        <CardContent>
          <Button asChild className="w-full">
            <Link to={homePath}>Quay về trang chính</Link>
          </Button>
        </CardContent>
      </Card>
    </div>
  )
}
