import { AlertCircle, Loader2, LockOpen, ShieldAlert, ShieldCheck } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/components/ui/card'
import { getErrorMessage } from '@/shared/errorMessages'
import { useStudentViolations } from '../hooks/useViolations'
import { formatDateTimeVN, isBanned, type StudentViolations } from '../types'

interface StudentViolationsPanelProps {
  studentId: string
  onUnban: (student: StudentViolations) => void
}

export function StudentViolationsPanel({ studentId, onUnban }: StudentViolationsPanelProps) {
  const { data, isLoading, error } = useStudentViolations(studentId)

  if (isLoading) {
    return (
      <div className="flex items-center justify-center gap-2 rounded-2xl border border-border/80 bg-card px-4 py-10 text-sm text-muted-foreground">
        <Loader2 className="size-5 animate-spin" aria-label="Đang tải" />
        <span>Đang tải lịch sử vi phạm...</span>
      </div>
    )
  }

  if (error) {
    return (
      <div
        role="alert"
        className="flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
      >
        <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
        <span>{getErrorMessage(error)}</span>
      </div>
    )
  }

  if (!data) return null

  const banned = isBanned(data.bookingBannedUntil)

  return (
    <Card className="rounded-2xl border-border/80 shadow-xs" data-testid="violations-panel">
      <CardHeader className="border-b border-border/70">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="space-y-1">
            <CardTitle className="text-base">{data.fullName}</CardTitle>
            <p className="font-mono text-xs text-muted-foreground">{data.studentCode ?? '—'}</p>
          </div>

          {banned && (
            <Button type="button" size="sm" onClick={() => onUnban(data)}>
              <LockOpen className="size-4" aria-hidden />
              <span>Gỡ khóa</span>
            </Button>
          )}
        </div>
      </CardHeader>

      <CardContent className="space-y-4 pt-4">
        <div
          data-testid="ban-status"
          className={
            banned
              ? 'flex items-start gap-2.5 rounded-xl border border-destructive/25 bg-destructive/10 px-3 py-2.5 text-sm text-destructive'
              : 'flex items-start gap-2.5 rounded-xl border border-emerald-200 bg-emerald-50 px-3 py-2.5 text-sm text-emerald-900'
          }
        >
          {banned ? (
            <ShieldAlert className="mt-0.5 size-4 shrink-0" aria-hidden />
          ) : (
            <ShieldCheck className="mt-0.5 size-4 shrink-0" aria-hidden />
          )}
          <span>
            {banned && data.bookingBannedUntil
              ? `Đang bị khóa đặt chỗ đến ${formatDateTimeVN(data.bookingBannedUntil)}`
              : 'Không bị khóa đặt chỗ'}
          </span>
        </div>

        <div className="space-y-2">
          <div className="flex items-center justify-between gap-2">
            <h3 className="text-sm font-semibold text-foreground">Lịch sử vắng mặt</h3>
            <Badge variant="outline">{data.violations.length} lần</Badge>
          </div>

          {data.violations.length === 0 ? (
            <p className="py-6 text-center text-sm text-muted-foreground">
              Sinh viên này chưa có vi phạm nào.
            </p>
          ) : (
            <ul className="divide-y divide-border/60">
              {data.violations.map((violation) => (
                <li
                  key={violation.id}
                  className="flex flex-wrap items-center justify-between gap-2 py-2.5"
                >
                  <span className="font-mono text-sm text-foreground">{violation.tripCode}</span>
                  <span className="text-xs text-muted-foreground tabular-nums">
                    {formatDateTimeVN(violation.occurredAt)}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </div>
      </CardContent>
    </Card>
  )
}
