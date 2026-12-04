import { useState } from 'react'
import { AlertCircle, ArrowRight, Columns2, Fuel, Lightbulb, Users } from 'lucide-react'
import { useChangeTripVehicle } from '@/features/trips/hooks/useChangeTripVehicle'
import type { TripSummary } from '@/features/trips/types'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/components/ui/card'
import { getErrorMessage } from '@/shared/errorMessages'
import { useVehicleSuggestions } from '../hooks/useVehicleSuggestions'
import type { VehicleSuggestion } from '../types'
import { SuggestionComparisonDialog } from './SuggestionComparisonDialog'

const MAX_REASON_LENGTH = 500
const moneyFormat = new Intl.NumberFormat('vi-VN')

const KIND_LABELS: Record<VehicleSuggestion['kind'], string> = {
  WAITLIST_RESCUE: 'Cứu hàng chờ',
  FUEL_SAVING: 'Tiết kiệm xăng',
  NO_SOLUTION: 'Thiếu xe',
}

const suggestionKey = (s: VehicleSuggestion) => `${s.tripId}:${s.suggestedVehicle?.id ?? 'none'}`

interface VehicleSuggestionsPanelProps {
  serviceDate: string
  onApplied: (message: string, trip: TripSummary) => void
}

/** BR-29: chỉ gợi ý; "Áp dụng" mới đổi xe, bằng đúng chức năng đổi xe có sẵn. Bỏ qua chỉ ẩn thẻ trong phiên này. */
export function VehicleSuggestionsPanel({ serviceDate, onApplied }: VehicleSuggestionsPanelProps) {
  const { data: suggestions = [], isLoading, error } = useVehicleSuggestions(serviceDate)
  const changeVehicle = useChangeTripVehicle()
  const [dismissed, setDismissed] = useState<ReadonlySet<string>>(new Set())
  const [applyFailure, setApplyFailure] = useState<{ key: string; error: unknown } | null>(null)
  const [compareKey, setCompareKey] = useState<string | null>(null)

  const visible = suggestions.filter((s) => !dismissed.has(suggestionKey(s)))
  const compared = visible.find((s) => suggestionKey(s) === compareKey) ?? null

  function handleDismiss(suggestion: VehicleSuggestion) {
    const key = suggestionKey(suggestion)
    setDismissed((prev) => new Set(prev).add(key))
    if (compareKey === key) setCompareKey(null)
  }

  function handleApply(suggestion: VehicleSuggestion) {
    const target = suggestion.suggestedVehicle
    if (!target) return
    const key = suggestionKey(suggestion)
    setApplyFailure(null)
    changeVehicle.mutate(
      {
        tripId: suggestion.tripId,
        vehicleId: target.id,
        reason: `Gợi ý hệ thống: ${suggestion.reason}`.slice(0, MAX_REASON_LENGTH),
      },
      {
        onSuccess: (trip) => {
          setCompareKey(null)
          onApplied(
            `Đã đổi xe cho chuyến ${trip.tripCode} sang ${target.licensePlate} theo gợi ý hệ thống.`,
            trip,
          )
        },
        onError: (e) => setApplyFailure({ key, error: e }),
      },
    )
  }

  return (
    <Card data-testid="vehicle-suggestions" className="rounded-2xl border-border/80 shadow-xs">
      <CardHeader className="flex flex-row items-center gap-2">
        <Lightbulb className="size-4 text-primary" aria-hidden />
        <CardTitle>Gợi ý đổi xe</CardTitle>
        <Badge variant="outline">{visible.length}</Badge>
      </CardHeader>
      <CardContent className="space-y-3">
        <p className="text-xs text-muted-foreground">
          Hệ thống chỉ đề xuất; số tiền xăng là ước tính. Chỉ đổi xe khi bạn bấm Áp dụng.
        </p>

        {error && (
          <div
            role="alert"
            className="flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
          >
            <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
            <span>{getErrorMessage(error)}</span>
          </div>
        )}

        {isLoading ? (
          <p className="text-sm text-muted-foreground">Đang tính gợi ý đổi xe...</p>
        ) : !error && visible.length === 0 ? (
          <p className="text-sm text-muted-foreground">Chưa có gợi ý đổi xe cho ngày này.</p>
        ) : (
          visible.map((suggestion) => {
            const key = suggestionKey(suggestion)
            const saving =
              suggestion.estimatedSavingVnd === null ? null : Number(suggestion.estimatedSavingVnd)
            const failure = applyFailure?.key === key ? applyFailure.error : null
            const KindIcon =
              suggestion.kind === 'WAITLIST_RESCUE'
                ? Users
                : suggestion.kind === 'NO_SOLUTION'
                  ? AlertCircle
                  : Fuel
            return (
              <div
                key={key}
                data-testid="vehicle-suggestion-card"
                className="space-y-2.5 rounded-xl border border-border/70 p-3"
              >
                <div className="flex flex-wrap items-center gap-2">
                  <span className="font-mono text-xs font-semibold">{suggestion.tripCode}</span>
                  <Badge variant="secondary" className="gap-1">
                    <KindIcon className="size-3" aria-hidden />
                    {KIND_LABELS[suggestion.kind]}
                  </Badge>
                </div>

                <div className="flex flex-wrap items-center gap-2 text-sm">
                  <span>
                    {suggestion.currentVehicle
                      ? `${suggestion.currentVehicle.licensePlate} (${Number(suggestion.currentVehicle.capacity)} ghế)`
                      : 'Chưa gắn xe'}
                  </span>
                  <ArrowRight className="size-4 text-muted-foreground" aria-hidden />
                  <span className="font-medium">
                    {suggestion.suggestedVehicle
                      ? `${suggestion.suggestedVehicle.licensePlate} (${Number(suggestion.suggestedVehicle.capacity)} ghế)`
                      : 'Không có xe phù hợp'}
                  </span>
                </div>

                <p className="text-sm text-muted-foreground">{suggestion.reason}</p>
                {saving !== null && (
                  <p className="text-sm">
                    Tiết kiệm xăng ước tính: <strong>~{moneyFormat.format(saving)} đồng</strong>
                  </p>
                )}

                {failure !== null && (
                  <div
                    role="alert"
                    className="flex items-start gap-2 rounded-lg border border-destructive/25 bg-destructive/10 px-3 py-2 text-xs text-destructive"
                  >
                    <AlertCircle className="mt-0.5 size-3.5 shrink-0" aria-hidden />
                    <span>{getErrorMessage(failure)}</span>
                  </div>
                )}

                <div className="flex items-center gap-2">
                  {suggestion.suggestedVehicle && (
                    <Button
                      type="button"
                      size="sm"
                      disabled={changeVehicle.isPending}
                      onClick={() => handleApply(suggestion)}
                    >
                      {changeVehicle.isPending &&
                      changeVehicle.variables?.tripId === suggestion.tripId
                        ? 'Đang áp dụng...'
                        : 'Áp dụng'}
                    </Button>
                  )}
                  <Button
                    type="button"
                    size="sm"
                    variant="outline"
                    disabled={changeVehicle.isPending}
                    onClick={() => handleDismiss(suggestion)}
                  >
                    Bỏ qua
                  </Button>
                  {suggestion.comparison?.after && (
                    <Button
                      type="button"
                      size="sm"
                      variant="ghost"
                      className="gap-1"
                      onClick={() => setCompareKey(key)}
                    >
                      <Columns2 className="size-3.5" aria-hidden />
                      So sánh
                    </Button>
                  )}
                </div>
              </div>
            )
          })
        )}
      </CardContent>
      <SuggestionComparisonDialog
        suggestion={compared}
        onOpenChange={(open) => !open && setCompareKey(null)}
        onApply={handleApply}
        onDismiss={handleDismiss}
        applying={changeVehicle.isPending}
        failure={compared && applyFailure?.key === compareKey ? applyFailure.error : null}
      />
    </Card>
  )
}
