import { Link, useSearchParams } from 'react-router-dom'
import { AlertCircle, Loader2, Ticket } from 'lucide-react'
import { Button } from '@/shared/components/ui/button'
import { ApiError, getErrorMessage } from '@/shared/errorMessages'
import { PlaceholderPage } from '@/shared/pages/PlaceholderPage'
import { cn } from '@/shared/lib/utils'
import { BookingCard } from '../components/BookingCard'
import { useMyBookings } from '../hooks/useMyBookings'
import type { StatusGroup } from '../types'

const TABS: { value: StatusGroup; label: string }[] = [
  { value: 'ACTIVE', label: 'Đang hoạt động' },
  { value: 'HISTORY', label: 'Lịch sử' },
]

const EMPTY_TEXT: Record<StatusGroup, string> = {
  ACTIVE:
    'Bạn chưa có vé nào đang hoạt động. Hãy tra cứu chuyến xe và đặt chỗ cho chuyến đi sắp tới.',
  HISTORY: 'Chưa có vé nào trong lịch sử. Các vé đã đi, đã hủy hoặc hết hạn sẽ hiển thị tại đây.',
}

export function MyTicketsPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const statusGroup: StatusGroup =
    searchParams.get('statusGroup') === 'HISTORY' ? 'HISTORY' : 'ACTIVE'
  const { data, error, isPending } = useMyBookings(statusGroup)

  // shortcut: 404 = backend chưa có GET /bookings/my (#10) ⇒ hiện màn hình chờ; tự hết khi #10 merge.
  if (error instanceof ApiError && error.status === 404)
    return (
      <PlaceholderPage
        title="Vé của tôi"
        description="Màn hình theo dõi trạng thái vé đã đặt và thứ tự hàng chờ sẽ hiển thị khi API vé của tôi (issue #10) hoàn tất."
        badgeText="Phase 1 · Issue #13"
      />
    )

  return (
    <section className="mx-auto w-full max-w-2xl space-y-4">
      <h1 className="text-xl font-semibold tracking-tight text-foreground">Vé của tôi</h1>

      <div role="tablist" aria-label="Nhóm vé" className="flex gap-1 rounded-lg bg-muted p-1">
        {TABS.map((tab) => {
          const selected = tab.value === statusGroup
          return (
            <button
              key={tab.value}
              type="button"
              role="tab"
              aria-selected={selected}
              onClick={() => setSearchParams({ statusGroup: tab.value }, { replace: true })}
              className={cn(
                'min-h-9 flex-1 rounded-md px-3 text-sm font-medium transition-colors outline-none focus-visible:ring-3 focus-visible:ring-ring/50',
                selected
                  ? 'bg-background text-foreground shadow-xs'
                  : 'text-muted-foreground hover:text-foreground',
              )}
            >
              {tab.label}
            </button>
          )
        })}
      </div>

      <div role="tabpanel" className="space-y-3">
        {isPending ? (
          <div className="flex justify-center py-10 text-muted-foreground">
            <Loader2 className="size-5 animate-spin" aria-label="Đang tải" />
          </div>
        ) : error ? (
          <div
            role="alert"
            className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-3.5 py-3 text-sm text-destructive"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" />
            <span>{getErrorMessage(error)}</span>
          </div>
        ) : data.length === 0 ? (
          <div className="flex flex-col items-center rounded-2xl border border-border/80 bg-card px-6 py-12 text-center">
            <Ticket className="mb-3 size-8 text-muted-foreground" aria-hidden />
            <p className="max-w-sm text-sm text-muted-foreground">{EMPTY_TEXT[statusGroup]}</p>
            <Button asChild className="mt-4">
              <Link to="/trips">Tra cứu chuyến xe</Link>
            </Button>
          </div>
        ) : (
          data.map((booking) => <BookingCard key={booking.bookingId} booking={booking} />)
        )}
      </div>
    </section>
  )
}
