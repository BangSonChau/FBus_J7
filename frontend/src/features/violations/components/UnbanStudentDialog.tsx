import { useState, type FormEvent } from 'react'
import { AlertCircle, Info, LockOpen } from 'lucide-react'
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
import { useUnbanStudent } from '../hooks/useViolations'
import { MAX_UNBAN_REASON_LENGTH, formatDateTimeVN, type StudentViolations } from '../types'

interface UnbanStudentDialogProps {
  student: StudentViolations | null
  onOpenChange: (open: boolean) => void
  onUnbanned: (student: StudentViolations) => void
}

export function UnbanStudentDialog({ student, onOpenChange, onUnbanned }: UnbanStudentDialogProps) {
  const [reason, setReason] = useState('')
  const [clientError, setClientError] = useState<string | null>(null)
  const unban = useUnbanStudent()

  function handleOpenChange(nextOpen: boolean) {
    if (!nextOpen) {
      setReason('')
      setClientError(null)
      unban.reset()
    }
    onOpenChange(nextOpen)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!student) return

    const trimmedReason = reason.trim()
    if (!trimmedReason) {
      setClientError('Vui lòng nhập lý do gỡ khóa.')
      return
    }

    setClientError(null)
    unban.mutate(
      { studentId: student.studentId, reason: trimmedReason },
      {
        onSuccess: () => {
          handleOpenChange(false)
          onUnbanned(student)
        },
      },
    )
  }

  const errorMessage = clientError ?? (unban.error ? getErrorMessage(unban.error) : null)

  return (
    <Dialog open={student !== null} onOpenChange={handleOpenChange}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader className="space-y-2 text-left">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
              <LockOpen className="size-5" aria-hidden />
            </div>
            <div className="space-y-0.5">
              <DialogTitle className="text-base font-semibold">Gỡ khóa đặt chỗ</DialogTitle>
              <DialogDescription className="text-xs">
                {student
                  ? `${student.fullName}${student.studentCode ? ` · ${student.studentCode}` : ''}`
                  : null}
              </DialogDescription>
            </div>
          </div>
        </DialogHeader>

        <form onSubmit={handleSubmit} noValidate className="space-y-4">
          <div className="flex items-start gap-2.5 rounded-xl border border-amber-200/80 bg-amber-50/70 px-3 py-2.5 text-xs leading-relaxed text-amber-900">
            <Info className="mt-0.5 size-4 shrink-0 text-amber-600" aria-hidden />
            <span>
              Sinh viên đang bị khóa đến{' '}
              {student?.bookingBannedUntil ? formatDateTimeVN(student.bookingBannedUntil) : '—'}. Gỡ
              khóa để họ đặt chỗ lại ngay; các lần vi phạm đã ghi vẫn được giữ.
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

          <div className="space-y-1.5">
            <Label htmlFor="unban-reason">Lý do gỡ khóa *</Label>
            <Input
              id="unban-reason"
              placeholder="VD: Sinh viên có xác nhận xe gặp sự cố"
              value={reason}
              maxLength={MAX_UNBAN_REASON_LENGTH}
              onChange={(event) => {
                setReason(event.target.value)
                if (clientError) setClientError(null)
              }}
              disabled={unban.isPending}
              required
            />
          </div>

          <DialogFooter className="gap-2 sm:gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => handleOpenChange(false)}
              disabled={unban.isPending}
            >
              Hủy
            </Button>
            <Button type="submit" disabled={unban.isPending}>
              {unban.isPending ? 'Đang gỡ khóa...' : 'Xác nhận gỡ khóa'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
