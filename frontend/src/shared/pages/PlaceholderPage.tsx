import { FBusLogo } from '@/shared/components/FBusLogo'
import { Badge } from '@/shared/components/ui/badge'

interface PlaceholderPageProps {
  title: string
  description: string
  badgeText?: string
}

export function PlaceholderPage({
  title,
  description,
  badgeText = 'Sắp ra mắt',
}: PlaceholderPageProps) {
  return (
    <section className="mx-auto flex max-w-xl flex-col items-center rounded-2xl border border-border/80 bg-card px-6 py-14 text-center shadow-xs sm:px-10">
      <FBusLogo size="md" className="mb-5 opacity-90" />
      <Badge variant="secondary" className="mb-3 font-normal">
        {badgeText}
      </Badge>
      <h1 className="text-xl font-semibold tracking-tight text-foreground">{title}</h1>
      <p className="mt-2 max-w-md text-sm leading-relaxed text-muted-foreground">{description}</p>
    </section>
  )
}
