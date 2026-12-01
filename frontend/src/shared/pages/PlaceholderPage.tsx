import { Clock } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Card, CardDescription, CardHeader, CardTitle } from '@/shared/components/ui/card'

interface PlaceholderPageProps {
  title: string
  description: string
  badgeText?: string
}

export function PlaceholderPage({
  title,
  description,
  badgeText = 'Đang phát triển',
}: PlaceholderPageProps) {
  return (
    <Card className="mx-auto max-w-2xl">
      <CardHeader className="space-y-2">
        <div className="flex items-center gap-2">
          <Clock className="size-4 text-muted-foreground" />
          <Badge variant="secondary">{badgeText}</Badge>
        </div>
        <CardTitle>{title}</CardTitle>
        <CardDescription>{description}</CardDescription>
      </CardHeader>
    </Card>
  )
}
