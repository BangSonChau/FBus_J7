import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { AlertCircle, CheckCircle2, Loader2, Ticket } from 'lucide-react'
import { Button } from '@/shared/components/ui/button'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import { BookingCard } from '../components/BookingCard'
import { CancelBookingDialog } from '../components/CancelBookingDialog'
import { SwitchTripDialog } from '../components/SwitchTripDialog'
import { useMyBookings } from '../hooks/useMyBookings'
import type { MyBooking, StatusGroup } from '../types'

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
  const [cancellingBooking, setCancellingBooking] = useState<MyBooking | null>(null)
  const [switchingBooking, setSwitchingBooking] = useState<MyBooking | null>(null)
  const [cancelSuccess, setCancelSuccess] = useState<string | null>(null)

  return (
    <section className="mx-auto w-full max-w-2xl space-y-4">
      <h1 className="text-xl font-semibold tracking-tight text-foreground">Vé của tôi</h1>

      <div
        role="tablist"
        aria-label="Nhóm vé"
        className="flex gap-1 rounded-xl border border-border/80 bg-muted/60 p-1"
      >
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
        {cancelSuccess && (
          <div
            role="status"
            className="animate-in fade-in slide-in-from-top-2 flex items-center gap-2.5 rounded-2xl border border-primary/25 bg-orange-50/70 px-3.5 py-3 text-sm text-foreground duration-200"
          >
            <CheckCircle2 className="size-4 shrink-0 text-primary" aria-hidden />
            <span>{cancelSuccess}</span>
          </div>
        )}

        {isPending ? (
          <div className="flex justify-center py-10 text-muted-foreground">
            <Loader2 className="size-5 animate-spin" aria-label="Đang tải" />
          </div>
        ) : error ? (
          <div
            role="alert"
            className="animate-in fade-in slide-in-from-top-2 flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-3.5 py-3 text-sm text-destructive duration-200"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" />
            <span>{getErrorMessage(error)}</span>
          </div>
        ) : data.length === 0 ? (
          <div className="flex flex-col items-center rounded-2xl border border-dashed border-primary/30 bg-card px-6 py-12 text-center shadow-xs">
            <div className="mb-3 flex size-12 items-center justify-center rounded-2xl bg-primary/10 text-primary">
              <Ticket className="size-6" aria-hidden />
            </div>
            <p className="max-w-sm text-sm text-muted-foreground">{EMPTY_TEXT[statusGroup]}</p>
            <Button asChild className="mt-4 shadow-sm shadow-primary/20">
              <Link to="/trips">Tra cứu chuyến xe</Link>
            </Button>
          </div>
        ) : (
          data.map((booking) => (
            <BookingCard
              key={booking.bookingId}
              booking={booking}
              onRequestCancel={(target) => {
                setCancelSuccess(null)
                setCancellingBooking(target)
              }}
              onRequestSwitch={(target) => {
                setCancelSuccess(null)
                setSwitchingBooking(target)
              }}
            />
          ))
        )}
      </div>

      <CancelBookingDialog
        booking={cancellingBooking}
        onOpenChange={(open) => {
          if (!open) setCancellingBooking(null)
        }}
        onCancelled={(cancelled) => {
          setCancelSuccess(
            `Đã hủy vé tuyến ${cancelled.trip.originStop.name} → ${cancelled.trip.destinationStop.name}.`,
          )
        }}
      />

      <SwitchTripDialog
        booking={switchingBooking}
        onOpenChange={(open) => {
          if (!open) setSwitchingBooking(null)
        }}
        onSwitched={(_switched, targetTripCode) => {
          setCancelSuccess(
            targetTripCode
              ? `Đã đổi sang chuyến ${targetTripCode} thành công.`
              : 'Đã đổi chuyến thành công.',
          )
        }}
      />
    </section>
  )
}
