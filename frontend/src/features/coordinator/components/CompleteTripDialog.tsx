import { AlertCircle, AlertTriangle, Info } from 'lucide-react'
import { Button } from '@/shared/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/shared/components/ui/dialog'

interface CompleteTripDialogProps {
  open: boolean
  tripCode: string
  boardedCount: number
  /** Số vé còn CONFIRMED (chưa lên xe) — sẽ bị chốt NO_SHOW khi hoàn tất. */
  willBeNoShowCount: number
  isPending: boolean
  errorMessage: string | null
  onOpenChange: (open: boolean) => void
  onConfirm: () => void
}

export function CompleteTripDialog({
  open,
  tripCode,
  boardedCount,
  willBeNoShowCount,
  isPending,
  errorMessage,
  onOpenChange,
  onConfirm,
}: CompleteTripDialogProps) {
  return (
    <Dialog open={open} onOpenChange={(next) => (isPending ? undefined : onOpenChange(next))}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader className="space-y-2 text-left">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-destructive/10 text-destructive">
              <AlertTriangle className="size-5" aria-hidden />
            </div>
            <div className="space-y-0.5">
              <DialogTitle className="text-base font-semibold">
                Hoàn tất chuyến {tripCode}
              </DialogTitle>
              <DialogDescription className="text-xs">
                Sau khi hoàn tất, bạn không thể điểm danh lại chuyến này.
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        <div className="space-y-2 rounded-2xl border border-border/80 bg-card p-3 text-sm shadow-xs">
          <p className="flex items-center justify-between gap-2">
            <span className="text-muted-foreground">Đã lên xe</span>
            <span className="font-semibold text-foreground tabular-nums">{boardedCount}</span>
          </p>
          <p className="flex items-center justify-between gap-2">
            <span className="text-muted-foreground">Sẽ bị chốt vắng mặt</span>
            <span
              data-testid="will-be-no-show"
              className="font-semibold text-destructive tabular-nums"
            >
              {willBeNoShowCount}
            </span>
          </p>
        </div>

        <div className="flex items-start gap-2.5 rounded-xl border border-amber-200/80 bg-amber-50/70 px-3 py-2.5 text-xs leading-relaxed text-amber-900">
          <Info className="mt-0.5 size-4 shrink-0 text-amber-600" aria-hidden />
          <span>
            {willBeNoShowCount > 0
              ? `${willBeNoShowCount} sinh viên chưa lên xe sẽ bị ghi nhận vắng mặt: họ nhận cảnh báo, và đủ 3 lần trong 30 ngày sẽ bị tạm khóa đặt chỗ 7 ngày.`
              : 'Tất cả sinh viên có chỗ đã lên xe hoặc đã được điểm danh, không có ai bị chốt vắng mặt thêm.'}
          </span>
        </div>

        {errorMessage && (
          <div
            role="alert"
            className="flex items-start gap-2 rounded-xl border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
            <span>{errorMessage}</span>
          </div>
        )}

        <DialogFooter className="gap-2 sm:gap-2">
          <Button
            type="button"
            variant="outline"
            onClick={() => onOpenChange(false)}
            disabled={isPending}
          >
            Quay lại
          </Button>
          <Button type="button" variant="destructive" onClick={onConfirm} disabled={isPending}>
            {isPending ? 'Đang hoàn tất...' : 'Xác nhận hoàn tất'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
