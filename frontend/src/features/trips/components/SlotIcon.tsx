import { Clock, Moon, Sun, Sunrise, Sunset } from 'lucide-react'

interface SlotIconProps {
  slotKey: string
  className?: string
}

export function SlotIcon({ slotKey, className = 'size-3.5' }: SlotIconProps) {
  if (slotKey === 'SLOT_1_MORNING') return <Sunrise className={className} />
  if (slotKey === 'SLOT_2_MORNING') return <Sun className={className} />
  if (slotKey === 'SLOT_3_AFTERNOON') return <Sunset className={className} />
  if (slotKey === 'SLOT_4_EVENING') return <Moon className={className} />
  return <Clock className={className} />
}
