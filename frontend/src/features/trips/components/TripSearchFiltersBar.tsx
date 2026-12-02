import { Calendar, Filter } from 'lucide-react'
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
  SLOT_OPTIONS,
  type SlotKey,
  type StopItem,
  type TripDirection,
} from '../types'

interface TripSearchFiltersBarProps {
  date: string
  direction: TripDirection | 'ALL'
  stopId: string
  slotKey: SlotKey | 'ALL'
  stops: StopItem[]
  stopsLoading: boolean
  onDateChange: (date: string) => void
  onDirectionChange: (direction: TripDirection | 'ALL') => void
  onStopChange: (stopId: string) => void
  onSlotChange: (slotKey: SlotKey | 'ALL') => void
}

export function TripSearchFiltersBar({
  date,
  direction,
  stopId,
  slotKey,
  stops,
  stopsLoading,
  onDateChange,
  onDirectionChange,
  onStopChange,
  onSlotChange,
}: TripSearchFiltersBarProps) {
  const pickupStops = stops.filter((stop) => !stop.isCampus && stop.isActive)

  const stopLabel =
    direction === 'TO_CAMPUS'
      ? 'Điểm đón'
      : direction === 'FROM_CAMPUS'
        ? 'Điểm trả'
        : 'Điểm đón / trả'

  return (
    <Card className="border-border/80 shadow-xs">
      <CardContent className="space-y-4 pt-5">
        <div className="flex items-center gap-2 text-sm font-medium text-foreground">
          <Filter className="size-4 text-primary" />
          <span>Bộ lọc chuyến xe</span>
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <div className="space-y-1.5">
            <Label htmlFor="search-date">Ngày chạy</Label>
            <div className="relative">
              <Calendar className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                id="search-date"
                type="date"
                value={date}
                onChange={(e) => onDateChange(e.target.value)}
                className="pl-9"
              />
            </div>
          </div>

          <div className="space-y-1.5">
            <Label>Chiều di chuyển</Label>
            <div
              role="group"
              aria-label="Chiều di chuyển"
              className="grid grid-cols-3 rounded-lg border border-border bg-muted/60 p-1"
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
                      'rounded-md px-2 py-1.5 text-xs font-medium transition-colors',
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
              <SelectTrigger id="search-stop" className="w-full">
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

          <div className="space-y-1.5">
            <Label htmlFor="search-slot">Khung slot</Label>
            <Select
              value={slotKey}
              onValueChange={(value) => onSlotChange(value as SlotKey | 'ALL')}
            >
              <SelectTrigger id="search-slot" className="w-full">
                <SelectValue placeholder="Tất cả slot" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="ALL">Tất cả slot</SelectItem>
                {SLOT_OPTIONS.map((option) => (
                  <SelectItem key={option.value} value={option.value}>
                    {option.label}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>
      </CardContent>
    </Card>
  )
}
