import { Link } from 'react-router-dom'
import { Compass } from 'lucide-react'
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

export function NotFoundPage() {
  const { user } = useAuth()
  const homePath = user ? ROLE_HOME_PATH[user.role] : '/login'

  return (
    <div className="flex min-h-[70svh] items-center justify-center px-4 py-8">
      <Card className="w-full max-w-md text-center">
        <CardHeader className="items-center space-y-2">
          <div className="flex size-12 items-center justify-center rounded-full bg-muted text-muted-foreground">
            <Compass className="size-6" />
          </div>
          <Badge variant="secondary">404</Badge>
          <CardTitle>Không tìm thấy trang</CardTitle>
          <CardDescription>
            Đường dẫn bạn truy cập không tồn tại hoặc đã được thay đổi.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <Button asChild className="w-full">
            <Link to={homePath}>Về trang chính</Link>
          </Button>
        </CardContent>
      </Card>
    </div>
  )
}
