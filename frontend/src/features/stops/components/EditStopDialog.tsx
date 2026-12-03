import { useState, type FormEvent } from 'react'
import { AlertCircle, Info } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/shared/components/ui/dialog'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import { getErrorMessage } from '@/shared/errorMessages'
import { checkCoordinates, coordinateToInput } from '../coordinates'
import { useUpdateStop } from '../hooks/useUpdateStop'
import type { Stop } from '../services/stop.service'
import { CoordinateFields } from './CoordinateFields'

interface EditStopDialogProps {
  stop: Stop | null
  onOpenChange: (open: boolean) => void
  onUpdated?: (stopName: string) => void
}

interface EditStopFormProps {
  stop: Stop
  onClose: () => void
  onUpdated?: (stopName: string) => void
}

function EditStopForm({ stop, onClose, onUpdated }: EditStopFormProps) {
  const [name, setName] = useState(stop.name)
  const [address, setAddress] = useState(stop.address ?? '')
  const [isActive, setIsActive] = useState(stop.isActive)
  const [latitude, setLatitude] = useState(coordinateToInput(stop.latitude))
  const [longitude, setLongitude] = useState(coordinateToInput(stop.longitude))
  const [clientError, setClientError] = useState<string | null>(null)

  const updateStop = useUpdateStop()

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const trimmedName = name.trim()
    const trimmedAddress = address.trim()

    if (!trimmedName) {
      setClientError('Vui lòng nhập tên điểm tập kết.')
      return
    }
    if (trimmedName.length > 150) {
      setClientError('Tên trạm tối đa 150 ký tự.')
      return
    }
    if (trimmedAddress.length > 255) {
      setClientError('Địa chỉ tối đa 255 ký tự.')
      return
    }

    const coordinates = checkCoordinates(latitude, longitude)
    if (coordinates.error) {
      setClientError(coordinates.error)
      return
    }
    // Backend chưa hỗ trợ xóa tọa độ (gửi trống nghĩa là không đổi) nên chặn ngay để không gây hiểu nhầm.
    if (!coordinates.provided && stop.latitude != null) {
      setClientError('Chưa hỗ trợ xóa tọa độ. Hãy nhập tọa độ mới hoặc giữ nguyên tọa độ hiện tại.')
      return
    }

    setClientError(null)
    updateStop.mutate(
      {
        stopId: stop.id,
        body: {
          name: trimmedName,
          address: trimmedAddress,
          isActive,
          ...(coordinates.provided
            ? { latitude: coordinates.latitude, longitude: coordinates.longitude }
            : {}),
        },
      },
      {
        onSuccess: (updated) => {
          onClose()
          onUpdated?.(updated.name)
        },
      },
    )
  }

  const errorMessage = clientError ?? (updateStop.error ? getErrorMessage(updateStop.error) : null)
  const coordinatesChanged =
    coordinateToInput(stop.latitude) !== latitude.trim() ||
    coordinateToInput(stop.longitude) !== longitude.trim()

  return (
    <form onSubmit={handleSubmit} noValidate className="space-y-4">
      {errorMessage && (
        <div
          role="alert"
          className="flex items-start gap-2 rounded-lg border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{errorMessage}</span>
        </div>
      )}

      <div className="space-y-1.5">
        <Label htmlFor="edit-stop-name">Tên điểm tập kết *</Label>
        <Input
          id="edit-stop-name"
          value={name}
          onChange={(event) => {
            setName(event.target.value)
            if (clientError) setClientError(null)
          }}
          maxLength={150}
          disabled={updateStop.isPending}
          required
        />
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="edit-stop-address">Địa chỉ cụ thể</Label>
        <Input
          id="edit-stop-address"
          value={address}
          onChange={(event) => setAddress(event.target.value)}
          placeholder="Để trống nếu không có địa chỉ chi tiết"
          maxLength={255}
          disabled={updateStop.isPending}
        />
      </div>

      <CoordinateFields
        idPrefix="edit-stop"
        excludeStopId={stop.id}
        latitude={latitude}
        longitude={longitude}
        disabled={updateStop.isPending}
        onChange={(next) => {
          setLatitude(next.latitude)
          setLongitude(next.longitude)
          if (clientError) setClientError(null)
        }}
      />

      {coordinatesChanged && !stop.isCampus && (
        <div className="flex items-start gap-2 rounded-lg border border-amber-300 bg-amber-50/80 px-3 py-2 text-xs text-amber-950">
          <Info className="mt-0.5 size-4 shrink-0 text-amber-600" aria-hidden />
          <span>
            Đổi tọa độ sẽ xóa tuyến đã lưu của trạm này. Sau khi lưu, hãy bấm &ldquo;Tính lại
            tuyến&rdquo; để có giờ đến dự kiến.
          </span>
        </div>
      )}

      {(stop.isCampus || Number(stop.activeTripCount ?? 0) > 0) && (
        <div className="flex items-start gap-2 rounded-lg border border-amber-300 bg-amber-50/80 px-3 py-2 text-xs text-amber-950">
          <Info className="mt-0.5 size-4 shrink-0 text-amber-600" aria-hidden />
          <span>
            {stop.isCampus
              ? 'Trạm cơ sở ĐH FPT không thể tắt.'
              : `Trạm đang có ${stop.activeTripCount} chuyến chưa kết thúc: không thể tắt trạm và không thể sửa tên/địa chỉ nếu có chuyến đã chốt hoặc đang đón khách.`}
          </span>
        </div>
      )}

      <label className="flex cursor-pointer items-center gap-2.5 rounded-lg border border-border/80 bg-muted/30 px-3 py-2.5 text-sm">
        <input
          type="checkbox"
          checked={isActive}
          onChange={(event) => setIsActive(event.target.checked)}
          disabled={
            updateStop.isPending ||
            (stop.isActive && (stop.isCampus || Number(stop.activeTripCount ?? 0) > 0))
          }
          className="size-4 accent-primary"
        />
        <span>Đang hoạt động</span>
      </label>

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose} disabled={updateStop.isPending}>
          Hủy
        </Button>
        <Button type="submit" disabled={updateStop.isPending}>
          {updateStop.isPending ? 'Đang lưu...' : 'Lưu thay đổi'}
        </Button>
      </DialogFooter>
    </form>
  )
}

export function EditStopDialog({ stop, onOpenChange, onUpdated }: EditStopDialogProps) {
  return (
    <Dialog open={stop !== null} onOpenChange={onOpenChange}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-md">
        <DialogHeader>
          <div className="flex items-center gap-2">
            <DialogTitle>Cập nhật điểm tập kết</DialogTitle>
            {stop && <Badge variant="outline">{stop.code}</Badge>}
          </div>
          <DialogDescription>
            Chỉnh sửa tên hiển thị, địa chỉ đón khách hoặc bật/tắt khai thác trạm.
          </DialogDescription>
        </DialogHeader>

        {stop && (
          <EditStopForm
            key={stop.id}
            stop={stop}
            onClose={() => onOpenChange(false)}
            onUpdated={onUpdated}
          />
        )}
      </DialogContent>
    </Dialog>
  )
}
