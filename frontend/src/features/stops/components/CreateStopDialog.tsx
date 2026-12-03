import { useState, type FormEvent } from 'react'
import { AlertCircle } from 'lucide-react'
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
import { checkCoordinates } from '../coordinates'
import { useCreateStop } from '../hooks/useCreateStop'
import { CoordinateFields } from './CoordinateFields'

interface CreateStopDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  onCreated?: (stopName: string) => void
}

export function CreateStopDialog({ open, onOpenChange, onCreated }: CreateStopDialogProps) {
  const [code, setCode] = useState('')
  const [name, setName] = useState('')
  const [address, setAddress] = useState('')
  const [isCampus, setIsCampus] = useState(false)
  const [latitude, setLatitude] = useState('')
  const [longitude, setLongitude] = useState('')
  const [clientError, setClientError] = useState<string | null>(null)

  const createStop = useCreateStop()

  function resetForm() {
    setCode('')
    setName('')
    setAddress('')
    setIsCampus(false)
    setLatitude('')
    setLongitude('')
    setClientError(null)
    createStop.reset()
  }

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      resetForm()
    }
    onOpenChange(nextOpen)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmedCode = code.trim().toUpperCase()
    const trimmedName = name.trim()
    const trimmedAddress = address.trim()

    if (!trimmedCode || !trimmedName) {
      setClientError('Vui lòng nhập đầy đủ mã trạm và tên điểm tập kết.')
      return
    }
    if (trimmedCode.length > 30) {
      setClientError('Mã trạm tối đa 30 ký tự.')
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

    setClientError(null)
    createStop.mutate(
      {
        code: trimmedCode,
        name: trimmedName,
        address: trimmedAddress || null,
        isCampus,
        ...(coordinates.provided
          ? { latitude: coordinates.latitude, longitude: coordinates.longitude }
          : {}),
      },
      {
        onSuccess: (created) => {
          handleOpenChange(false)
          onCreated?.(created.name)
        },
      },
    )
  }

  const errorMessage = clientError ?? (createStop.error ? getErrorMessage(createStop.error) : null)

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Thêm điểm tập kết mới</DialogTitle>
          <DialogDescription>
            Mã trạm sẽ được chuẩn hóa viết hoa (ví dụ: SUOI_TIEN).
          </DialogDescription>
        </DialogHeader>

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
            <Label htmlFor="create-stop-code">Mã trạm *</Label>
            <Input
              id="create-stop-code"
              value={code}
              onChange={(event) => {
                setCode(event.target.value)
                if (clientError) setClientError(null)
              }}
              placeholder="VD: SUOI_TIEN"
              maxLength={30}
              disabled={createStop.isPending}
              required
            />
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="create-stop-name">Tên điểm tập kết *</Label>
            <Input
              id="create-stop-name"
              value={name}
              onChange={(event) => {
                setName(event.target.value)
                if (clientError) setClientError(null)
              }}
              placeholder="VD: Trạm xe bus Suối Tiên"
              maxLength={150}
              disabled={createStop.isPending}
              required
            />
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="create-stop-address">Địa chỉ cụ thể</Label>
            <Input
              id="create-stop-address"
              value={address}
              onChange={(event) => setAddress(event.target.value)}
              placeholder="VD: Cổng chính Khu du lịch Suối Tiên, TP. Thủ Đức"
              maxLength={255}
              disabled={createStop.isPending}
            />
          </div>

          <CoordinateFields
            idPrefix="create-stop"
            latitude={latitude}
            longitude={longitude}
            disabled={createStop.isPending}
            onChange={(next) => {
              setLatitude(next.latitude)
              setLongitude(next.longitude)
              if (clientError) setClientError(null)
            }}
          />

          <label className="flex cursor-pointer items-center gap-2.5 rounded-lg border border-border/80 bg-muted/30 px-3 py-2.5 text-sm">
            <input
              type="checkbox"
              checked={isCampus}
              onChange={(event) => setIsCampus(event.target.checked)}
              disabled={createStop.isPending}
              className="size-4 accent-primary"
            />
            <span>Đây là cơ sở Đại học FPT (Campus)</span>
          </label>

          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={createStop.isPending}
            >
              Hủy
            </Button>
            <Button type="submit" disabled={createStop.isPending}>
              {createStop.isPending ? 'Đang lưu...' : 'Tạo trạm'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
