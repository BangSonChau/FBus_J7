import { useState, type FormEvent } from 'react'
import { Wrench } from 'lucide-react'
import { Badge } from '@/shared/components/ui/badge'
import { Button } from '@/shared/components/ui/button'
import { Input } from '@/shared/components/ui/input'
import { Label } from '@/shared/components/ui/label'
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
  { role: 'STUDENT', email: 'student@fpt.edu.vn' },
  { role: 'ADMIN', email: 'admin@fbus.local' },
  { role: 'COORDINATOR', email: 'coordinator@fbus.local' },
]

export function DevLoginPanel({ isPending, onSubmit }: DevLoginPanelProps) {
  const [email, setEmail] = useState(DEV_PRESETS[0].email)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = email.trim()
    if (!trimmed) return
    onSubmit(trimmed)
  }

  return (
    <section className="space-y-3 rounded-lg border border-dashed border-border bg-muted/40 p-4">
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-1.5 text-xs font-medium text-muted-foreground">
          <Wrench className="size-3.5" />
          <span>Đăng nhập nhanh (Development)</span>
        </div>
        <Badge variant="outline">Dev only</Badge>
      </div>

      <div className="flex flex-wrap gap-1.5">
        {DEV_PRESETS.map((preset) => (
          <Button
            key={preset.role}
            type="button"
            size="sm"
            variant={email === preset.email ? 'secondary' : 'outline'}
            disabled={isPending}
            onClick={() => setEmail(preset.email)}
          >
            {ROLE_LABELS[preset.role]}
          </Button>
        ))}
      </div>

      <form onSubmit={handleSubmit} className="space-y-2.5">
        <div className="space-y-1.5">
          <Label htmlFor="dev-login-email">Email tài khoản mẫu</Label>
          <Input
            id="dev-login-email"
            type="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            placeholder="Nhập email đã seed trong backend/.env"
            autoComplete="email"
            disabled={isPending}
            required
          />
        </div>
        <Button type="submit" variant="secondary" className="w-full" disabled={isPending}>
          {isPending ? 'Đang đăng nhập...' : 'Đăng nhập nhanh'}
        </Button>
      </form>
    </section>
  )
}
