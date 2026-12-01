import { useState, type FormEvent } from 'react'
import { ChevronDown, ChevronUp } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
import { cn } from '@/shared/lib/utils'
import { ROLE_LABELS, type UserRole } from '../types'

interface DevLoginPanelProps {
  isPending: boolean
  onSubmit: (email: string) => void
}

interface DevPreset {
  role: UserRole
  email: string
}

const DEV_PRESETS: DevPreset[] = [
  { role: 'STUDENT', email: 'student.demo@fpt.edu.vn' },
  { role: 'ADMIN', email: 'admin@fbus.local' },
  { role: 'COORDINATOR', email: 'coordinator@fbus.local' },
]

export function DevLoginPanel({ isPending, onSubmit }: DevLoginPanelProps) {
  const [open, setOpen] = useState(false)
  const [email, setEmail] = useState(DEV_PRESETS[0].email)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = email.trim()
    if (!trimmed) return
    onSubmit(trimmed)
  }

  return (
    <section className="rounded-2xl border border-border/80 bg-muted/35 p-4 transition-colors">
      <button
        type="button"
        onClick={() => setOpen((prev) => !prev)}
        className="flex w-full items-center justify-between gap-2 text-left"
        aria-expanded={open}
      >
        <div className="flex items-center gap-2">
          <span className="text-xs font-medium text-foreground">Đăng nhập nhanh</span>
          <Badge variant="outline" className="text-[11px]">
            Dev
          </Badge>
        </div>
        {open ? (
          <ChevronUp className="size-4 text-muted-foreground" />
        ) : (
          <ChevronDown className="size-4 text-muted-foreground" />
        )}
      </button>

      {open && (
        <div className="mt-3.5 space-y-3">
          <div className="grid grid-cols-3 gap-1 rounded-xl bg-muted p-1">
            {DEV_PRESETS.map((preset) => {
              const isSelected = email === preset.email
              return (
                <button
                  key={preset.role}
                  type="button"
                  disabled={isPending}
                  onClick={() => setEmail(preset.email)}
                  className={cn(
                    'rounded-lg px-2 py-1.5 text-xs font-medium transition-all',
                    isSelected
                      ? 'bg-background text-foreground shadow-xs'
                      : 'text-muted-foreground hover:text-foreground',
                  )}
                >
                  {ROLE_LABELS[preset.role]}
                </button>
              )
            })}
          </div>

          <form onSubmit={handleSubmit} className="space-y-2.5">
            <div className="space-y-1.5">
              <Label htmlFor="dev-login-email" className="text-xs text-muted-foreground">
                Email đã seed trong DB
              </Label>
              <Input
                id="dev-login-email"
                type="email"
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                placeholder="Nhập email đã seed trong backend/.env"
                autoComplete="email"
                className="h-9 bg-background"
                disabled={isPending}
                required
              />
            </div>
            <Button
              type="submit"
              variant="secondary"
              size="lg"
              className="w-full"
              disabled={isPending}
            >
              {isPending ? 'Đang đăng nhập...' : 'Vào bằng tài khoản mẫu'}
            </Button>
          </form>
        </div>
      )}
    </section>
  )
}
