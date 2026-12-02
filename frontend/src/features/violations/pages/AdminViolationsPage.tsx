import { useState, type FormEvent } from 'react'
import { AlertCircle, CheckCircle2, Loader2, Search, UserSearch, X } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Card, CardContent } from '@/shared/components/ui/card'
import { Input } from '@/shared/components/ui/input'
import { getErrorMessage } from '@/shared/errorMessages'
import { cn } from '@/shared/lib/utils'
import { StudentViolationsPanel } from '../components/StudentViolationsPanel'
import { UnbanStudentDialog } from '../components/UnbanStudentDialog'
import { useStudentSearch } from '../hooks/useViolations'
import { MIN_SEARCH_LENGTH, isBanned, type StudentViolations } from '../types'

export function AdminViolationsPage() {
  const [input, setInput] = useState('')
  const [term, setTerm] = useState<string | null>(null)
  const [clientError, setClientError] = useState<string | null>(null)
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [unbanTarget, setUnbanTarget] = useState<StudentViolations | null>(null)
  const [feedback, setFeedback] = useState<string | null>(null)

  const { data: students = [], isFetching, error } = useStudentSearch(term)

  function handleSearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = input.trim()
    if (trimmed.length < MIN_SEARCH_LENGTH) {
      setClientError(`Vui lòng nhập ít nhất ${MIN_SEARCH_LENGTH} ký tự (email, họ tên hoặc mã SV).`)
      return
    }
    setClientError(null)
    setFeedback(null)
    setSelectedId(null)
    setTerm(trimmed)
  }

  return (
    <section className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight text-foreground">
          Vi phạm &amp; khóa đặt chỗ
        </h1>
        <p className="text-sm text-muted-foreground">
          Tìm sinh viên để xem lịch sử vắng mặt (No-Show) và gỡ khóa khi có khiếu nại hợp lệ.
        </p>
      </div>

      {feedback && (
        <div
          role="status"
          className="flex items-start gap-2.5 rounded-2xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900"
        >
          <CheckCircle2 className="mt-0.5 size-4 shrink-0" aria-hidden />
          <span className="flex-1">{feedback}</span>
          <button
            type="button"
            onClick={() => setFeedback(null)}
            aria-label="Đóng thông báo"
            className="text-emerald-700 hover:text-emerald-900"
          >
            <X className="size-4" aria-hidden />
          </button>
        </div>
      )}

      <form onSubmit={handleSearch} noValidate className="flex flex-col gap-2 sm:flex-row">
        <div className="relative flex-1">
          <Search
            className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground"
            aria-hidden
          />
          <Input
            aria-label="Tìm sinh viên"
            placeholder="Email, họ tên hoặc mã sinh viên..."
            className="pl-9"
            value={input}
            onChange={(event) => {
              setInput(event.target.value)
              if (clientError) setClientError(null)
            }}
          />
        </div>
        <Button type="submit" disabled={isFetching}>
          {isFetching ? 'Đang tìm...' : 'Tìm sinh viên'}
        </Button>
      </form>

      {(clientError || error) && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-2xl border border-destructive/25 bg-destructive/10 px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" aria-hidden />
          <span>{clientError ?? getErrorMessage(error)}</span>
        </div>
      )}

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <Card className="rounded-2xl border-border/80 shadow-xs">
          <CardContent className="pt-4">
            {term === null ? (
              <p className="flex flex-col items-center gap-2 py-10 text-center text-sm text-muted-foreground">
                <UserSearch className="size-8 text-muted-foreground/60" aria-hidden />
                Nhập từ khóa để tìm sinh viên.
              </p>
            ) : isFetching && students.length === 0 ? (
              <p className="flex items-center justify-center gap-2 py-10 text-sm text-muted-foreground">
                <Loader2 className="size-4 animate-spin" aria-label="Đang tải" />
                Đang tìm...
              </p>
            ) : students.length === 0 && !error ? (
              <p className="py-10 text-center text-sm text-muted-foreground">
                Không tìm thấy sinh viên nào khớp với &ldquo;{term}&rdquo;.
              </p>
            ) : (
              <ul className="divide-y divide-border/60" aria-label="Kết quả tìm kiếm">
                {students.map((student) => {
                  const banned = isBanned(student.bookingBannedUntil)
                  const selected = student.id === selectedId
                  return (
                    <li key={student.id}>
                      <button
                        type="button"
                        onClick={() => setSelectedId(student.id)}
                        aria-pressed={selected}
                        className={cn(
                          'flex w-full flex-wrap items-center justify-between gap-2 rounded-xl px-2 py-2.5 text-left transition-colors hover:bg-muted/60',
                          selected && 'bg-orange-50',
                        )}
                      >
                        <span className="min-w-0">
                          <span className="block text-sm font-medium text-foreground">
                            {student.fullName}
                          </span>
                          <span className="block truncate text-xs text-muted-foreground">
                            {student.email}
                          </span>
                          <span className="block font-mono text-xs text-muted-foreground">
                            {student.studentCode ?? '—'}
                          </span>
                        </span>
                        {banned && (
                          <Badge className="bg-destructive/10 text-xs font-medium text-destructive">
                            Đang bị khóa
                          </Badge>
                        )}
                      </button>
                    </li>
                  )
                })}
              </ul>
            )}
          </CardContent>
        </Card>

        <div>
          {selectedId ? (
            <StudentViolationsPanel studentId={selectedId} onUnban={setUnbanTarget} />
          ) : (
            <div className="flex h-full min-h-40 items-center justify-center rounded-2xl border border-dashed border-border/80 px-4 py-10 text-center text-sm text-muted-foreground">
              Chọn một sinh viên để xem lịch sử vi phạm.
            </div>
          )}
        </div>
      </div>

      <UnbanStudentDialog
        student={unbanTarget}
        onOpenChange={(open) => {
          if (!open) setUnbanTarget(null)
        }}
        onUnbanned={(student) =>
          setFeedback(`Đã gỡ khóa đặt chỗ cho ${student.fullName}. Sinh viên có thể đặt chỗ lại.`)
        }
      />
    </section>
  )
}
