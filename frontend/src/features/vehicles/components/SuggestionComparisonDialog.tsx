import { AlertCircle, AlertTriangle } from 'lucide-react'
import { formatTimeVN } from '@/features/trips/types'
import { Button } from '@/shared/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/shared/components/ui/dialog'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import type { SuggestionComparison, SuggestionSnapshot, VehicleSuggestion } from '../types'

const moneyFormat = new Intl.NumberFormat('vi-VN')

const toMoney = (value: number | string | null | undefined) =>
  value === null || value === undefined ? null : Number(value)

const formatMoney = (value: number | null) =>
  value === null ? 'Chưa tính được' : `~${moneyFormat.format(value)} đ`

const formatVehicle = (s: SuggestionSnapshot) =>
  s.vehicle
    ? `${s.vehicle.name} — ${s.vehicle.licensePlate} (${Number(s.vehicle.capacity)} ghế)`
    : 'Chưa gắn xe'

/** Câu giải thích hệ quả của gợi ý (BR-30): ai được phục vụ thêm và chi phí đổi bao nhiêu. */
function explainComparison(comparison: SuggestionComparison): string {
  const { after, delta } = comparison
  if (!after || !delta) return 'Không có xe phù hợp để so sánh.'
  const served = Number(delta.servedCount)
  const cost = toMoney(delta.fuelCostVnd)
  const money = cost === null ? null : moneyFormat.format(Math.abs(cost))

  if (served > 0) {
    if (money === null)
      return `Phục vụ thêm ${served} sinh viên đang chờ (chưa tính được tiền xăng).`
    return cost! > 0
      ? `Tốn thêm ~${money} đ (ước tính) để phục vụ thêm ${served} sinh viên đang chờ.`
      : `Phục vụ thêm ${served} sinh viên đang chờ và tiết kiệm ~${money} đ (ước tính).`
  }
  if (cost !== null && cost < 0) {
    const spare = after.vehicle ? Number(after.vehicle.capacity) - Number(after.servedCount) : null
    const spareText = spare !== null && spare > 0 ? `, vẫn chừa ${spare} ghế` : ''
    return `Tiết kiệm ~${money} đ (ước tính)${spareText}; không ai mất chỗ.`
  }
  return 'Số sinh viên được phục vụ không đổi.'
}

interface SuggestionComparisonDialogProps {
  suggestion: VehicleSuggestion | null
  onOpenChange: (open: boolean) => void
  onApply: (suggestion: VehicleSuggestion) => void
  onDismiss: (suggestion: VehicleSuggestion) => void
  applying: boolean
  failure: unknown
}

/** Màn hình So sánh Trước/Sau cho một gợi ý đổi xe (BR-30). Áp dụng/Bỏ qua dùng lại xử lý của thẻ gợi ý. */
export function SuggestionComparisonDialog({
  suggestion,
  onOpenChange,
  onApply,
  onDismiss,
  applying,
  failure,
}: SuggestionComparisonDialogProps) {
  const comparison = suggestion?.comparison
  const before = comparison?.before
  const after = comparison?.after ?? null
  const delta = comparison?.delta ?? null
  const costDelta = toMoney(delta?.fuelCostVnd)
  const servedDelta = delta ? Number(delta.servedCount) : 0

  const rows: Array<{ label: string; before: string; after: string }> =
    before && after
      ? [
          { label: 'Xe', before: formatVehicle(before), after: formatVehicle(after) },
          {
            label: 'Được phục vụ',
            before: `${Number(before.servedCount)} sinh viên`,
            after: `${Number(after.servedCount)} sinh viên`,
          },
          {
            label: 'Còn chờ',
            before: `${Number(before.unservedCount)} sinh viên`,
            after: `${Number(after.unservedCount)} sinh viên`,
          },
          {
            label: 'Tiền xăng (ước tính)',
            before: formatMoney(toMoney(before.fuelCostVnd)),
            after: formatMoney(toMoney(after.fuelCostVnd)),
          },
          {
            label: 'Giờ đến dự kiến',
            before: formatTimeVN(before.estimatedArrivalTime),
            after: formatTimeVN(after.estimatedArrivalTime),
          },
        ]
      : []

  // Tăng chi phí = cam, giảm = xanh (BR-30: dương = tăng chi phí).
  const tone =
    costDelta !== null && costDelta > 0
      ? 'border-orange-300 bg-orange-50 text-orange-900 dark:border-orange-800 dark:bg-orange-950/40 dark:text-orange-200'
      : 'border-emerald-300 bg-emerald-50 text-emerald-900 dark:border-emerald-800 dark:bg-emerald-950/40 dark:text-emerald-200'

  return (
    <Dialog open={suggestion !== null} onOpenChange={onOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-2xl" data-testid="suggestion-comparison">
        <DialogHeader>
          <DialogTitle>So sánh trước / sau — {suggestion?.tripCode}</DialogTitle>
          <DialogDescription>
            Hệ quả nếu đổi xe theo gợi ý. Tiền xăng là ước tính; chỉ đổi khi bấm Áp dụng.
          </DialogDescription>
        </DialogHeader>

        {rows.length > 0 && (
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b text-left text-xs text-muted-foreground">
                <th scope="col" className="py-2 pr-3 font-medium">
                  <span className="sr-only">Chỉ số</span>
                </th>
                <th scope="col" className="py-2 pr-3 font-medium">
                  Trước
                </th>
                <th scope="col" className="py-2 font-medium">
                  Sau
                </th>
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.label} className="border-b last:border-0">
                  <th scope="row" className="py-2 pr-3 text-left font-medium text-muted-foreground">
                    {row.label}
                  </th>
                  <td className="py-2 pr-3">{row.before}</td>
                  <td
                    className={cn('py-2', row.before !== row.after && 'font-semibold')}
                    data-testid={`comparison-after-${row.label}`}
                  >
                    {row.after}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}

        {comparison && (
          <div
            data-testid="comparison-delta"
            data-tone={costDelta !== null && costDelta > 0 ? 'cost-up' : 'cost-down'}
            className={cn('space-y-1 rounded-xl border px-4 py-3 text-sm', tone)}
          >
            {delta && (
              <p className="font-medium">
                Chênh lệch: {servedDelta > 0 ? '+' : ''}
                {servedDelta} sinh viên được phục vụ ·{' '}
                {costDelta === null
                  ? 'tiền xăng chưa tính được'
                  : `${costDelta > 0 ? '+' : costDelta < 0 ? '−' : ''}${moneyFormat.format(Math.abs(costDelta))} đ tiền xăng (ước tính)`}
                {Number(delta.etaMinutes) !== 0 &&
                  ` · giờ đến ${Number(delta.etaMinutes) > 0 ? 'muộn' : 'sớm'} ${Math.abs(Number(delta.etaMinutes))} phút`}
              </p>
            )}
            <p>{explainComparison(comparison)}</p>
          </div>
        )}

        {comparison?.etaWarning && (
          <div
            role="status"
            className="flex items-start gap-2 rounded-xl border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900 dark:border-amber-800 dark:bg-amber-950/40 dark:text-amber-200"
          >
            <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden />
            <span>{comparison.etaWarning}</span>
          </div>
        )}

        {failure !== null && failure !== undefined && (
          <div
            role="alert"
            className="flex items-start gap-2 rounded-lg border border-destructive/25 bg-destructive/10 px-3 py-2 text-xs text-destructive"
          >
            <AlertCircle className="mt-0.5 size-3.5 shrink-0" aria-hidden />
            <span>{getErrorMessage(failure)}</span>
          </div>
        )}

        <DialogFooter>
          <Button
            type="button"
            variant="outline"
            disabled={applying || !suggestion}
            onClick={() => suggestion && onDismiss(suggestion)}
          >
            Bỏ qua
          </Button>
          <Button
            type="button"
            disabled={applying || !suggestion || !after}
            onClick={() => suggestion && onApply(suggestion)}
          >
            {applying ? 'Đang áp dụng...' : 'Áp dụng'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
