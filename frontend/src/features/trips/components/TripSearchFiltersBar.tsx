import { useState } from 'react'
import { Filter, RotateCcw } from 'lucide-react'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/shared/components/ui/select'
import { cn } from '@/shared/lib/utils'
import {
  DIRECTION_LABELS,
  formatLocalDateInput,
  getTomorrowDateInput,
  type StopItem,
  type TripDirection,
} from '../types'

interface TripSearchFiltersBarProps {
  date: string
  direction: TripDirection | 'ALL'
  stopId: string
  departureTime: string | 'ALL'
  departureTimes: string[]
  stops: StopItem[]
  stopsLoading: boolean
  onDateChange: (date: string) => void
  onDirectionChange: (direction: TripDirection | 'ALL') => void
  onStopChange: (stopId: string) => void
  onDepartureTimeChange: (time: string | 'ALL') => void
  onResetFilters: () => void
}

export function TripSearchFiltersBar({
  date,
  direction,
  stopId,
  departureTime,
  departureTimes,
  stops,
  stopsLoading,
  onDateChange,
  onDirectionChange,
  onStopChange,
  onDepartureTimeChange,
  onResetFilters,
}: TripSearchFiltersBarProps) {
  const pickupStops = stops.filter((stop) => !stop.isCampus && stop.isActive)
  const [todayDate] = useState(() => formatLocalDateInput(new Date()))
  const [tomorrowDate] = useState(getTomorrowDateInput)
  const hasActiveFilter = direction !== 'ALL' || stopId !== 'ALL' || departureTime !== 'ALL'

  const stopLabel =
    direction === 'TO_CAMPUS'
      ? 'Điểm đón'
      : direction === 'FROM_CAMPUS'
        ? 'Điểm trả'
        : 'Điểm đón / trả'

  return (
    <Card className="rounded-2xl border-border/80 shadow-xs">
      <CardContent className="space-y-4 pt-5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2 text-sm font-medium text-foreground">
            <Filter className="size-4 text-primary" />
            <span>Bộ lọc chuyến xe</span>
          </div>
          {hasActiveFilter && (
            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={onResetFilters}
              className="h-7 gap-1.5 px-2.5 text-xs text-muted-foreground hover:text-foreground"
            >
              <RotateCcw className="size-3.5" />
              <span>Đặt lại bộ lọc</span>
            </Button>
          )}
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-[190px_minmax(280px,1.35fr)_1fr] lg:items-end">
          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2">
              <Label htmlFor="search-date">Ngày chạy</Label>
              <div className="flex items-center gap-1">
                <button
                  type="button"
                  onClick={() => onDateChange(todayDate)}
                  className={cn(
                    'rounded-md px-1.5 py-0.5 text-[11px] font-medium transition-colors',
                    date === todayDate
                      ? 'bg-primary text-primary-foreground'
                      : 'bg-muted text-muted-foreground hover:text-foreground',
                  )}
                >
                  Hôm nay
                </button>
                <button
                  type="button"
                  onClick={() => onDateChange(tomorrowDate)}
                  className={cn(
                    'rounded-md px-1.5 py-0.5 text-[11px] font-medium transition-colors',
                    date === tomorrowDate
                      ? 'bg-primary text-primary-foreground'
                      : 'bg-muted text-muted-foreground hover:text-foreground',
                  )}
                >
                  Ngày mai
                </button>
              </div>
            </div>
            <Input
              id="search-date"
              type="date"
              value={date}
              onChange={(e) => onDateChange(e.target.value)}
              className="h-9"
            />
          </div>

          <div className="space-y-1.5">
            <Label>Chiều di chuyển</Label>
            <div
              role="group"
              aria-label="Chiều di chuyển"
              className="grid h-9 grid-cols-3 items-center rounded-lg border border-border bg-muted/60 p-1"
            >
              {(
                [
                  { value: 'ALL', label: 'Tất cả' },
                  { value: 'TO_CAMPUS', label: DIRECTION_LABELS.TO_CAMPUS },
                  { value: 'FROM_CAMPUS', label: DIRECTION_LABELS.FROM_CAMPUS },
                ] as const
              ).map((option) => {
                const active = direction === option.value
                return (
                  <button
                    key={option.value}
                    type="button"
                    aria-pressed={active}
                    onClick={() => onDirectionChange(option.value)}
                    className={cn(
                      'flex h-full items-center justify-center rounded-md px-2 text-xs font-medium whitespace-nowrap transition-colors',
                      active
                        ? 'bg-background text-foreground shadow-xs'
                        : 'text-muted-foreground hover:text-foreground',
                    )}
                  >
                    {option.label}
                  </button>
                )
              })}
            </div>
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="search-stop">{stopLabel}</Label>
            <Select value={stopId} onValueChange={onStopChange} disabled={stopsLoading}>
              <SelectTrigger id="search-stop" className="h-9 w-full">
                <SelectValue placeholder="Tất cả điểm" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="ALL">Tất cả điểm</SelectItem>
                {pickupStops.map((stop) => (
                  <SelectItem key={stop.id} value={stop.id}>
                    {stop.name}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>

        <div className="space-y-1.5">
          <Label>Giờ khởi hành</Label>
          <div
            role="group"
            aria-label="Giờ khởi hành"
            className="flex flex-wrap items-center gap-1.5"
          >
            <button
              type="button"
              aria-pressed={departureTime === 'ALL'}
              onClick={() => onDepartureTimeChange('ALL')}
              className={cn(
                'min-h-8 rounded-full border px-3 py-1 text-xs font-medium transition-colors outline-none focus-visible:ring-3 focus-visible:ring-ring/50',
                departureTime === 'ALL'
                  ? 'border-primary bg-primary text-primary-foreground shadow-xs'
                  : 'border-border bg-background text-muted-foreground hover:border-primary/40 hover:text-foreground',
              )}
            >
              Tất cả giờ
            </button>
            {departureTimes.map((time) => {
              const active = departureTime === time
              return (
                <button
                  key={time}
                  type="button"
                  aria-pressed={active}
                  onClick={() => onDepartureTimeChange(time)}
                  className={cn(
                    'min-h-8 rounded-full border px-3 py-1 text-xs font-medium tabular-nums transition-colors outline-none focus-visible:ring-3 focus-visible:ring-ring/50',
                    active
                      ? 'border-primary bg-primary text-primary-foreground shadow-xs'
                      : 'border-border bg-background text-muted-foreground hover:border-primary/40 hover:text-foreground',
                  )}
                >
                  {time}
                </button>
              )
            })}
          </div>
        </div>
      </CardContent>
    </Card>
  )
}
