import { cn } from '@/shared/lib/utils'

interface CuteBusIllustrationProps {
  className?: string
}

export function CuteBusIllustration({ className }: CuteBusIllustrationProps) {
  return (
    <svg
      viewBox="0 0 120 72"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      aria-hidden="true"
      className={cn('h-16 w-28', className)}
    >
      {/* Đám mây & lấp lánh nhỏ */}
      <circle cx="18" cy="18" r="3" className="fill-primary/20" />
      <circle cx="104" cy="14" r="2.5" className="fill-amber-400/50" />
      <path
        d="M95 22h10M100 17v10"
        stroke="currentColor"
        strokeWidth="2"
        strokeLinecap="round"
        className="text-primary/45"
      />
      {/* Mặt đường */}
      <line
        x1="12"
        y1="62"
        x2="108"
        y2="62"
        stroke="currentColor"
        strokeWidth="2.5"
        strokeLinecap="round"
        strokeDasharray="6 6"
        className="text-border"
      />
      {/* Thân xe bus bo tròn */}
      <rect
        x="22"
        y="16"
        width="76"
        height="38"
        rx="12"
        className="fill-primary/15 stroke-primary"
        strokeWidth="2.5"
      />
      {/* Dải màu cam FPTU */}
      <path
        d="M23.5 39h73v4a10 10 0 0 1-10 10h-53a10 10 0 0 1-10-10v-4Z"
        className="fill-primary"
      />
      {/* Cửa sổ */}
      <rect
        x="30"
        y="22"
        width="16"
        height="13"
        rx="4"
        className="fill-background stroke-primary/60"
        strokeWidth="1.8"
      />
      <rect
        x="51"
        y="22"
        width="16"
        height="13"
        rx="4"
        className="fill-background stroke-primary/60"
        strokeWidth="1.8"
      />
      <rect
        x="72"
        y="22"
        width="18"
        height="13"
        rx="4"
        className="fill-background stroke-primary/60"
        strokeWidth="1.8"
      />
      {/* Đèn trước */}
      <circle cx="94" cy="46" r="2.5" className="fill-amber-200" />
      {/* Bánh xe */}
      <circle
        cx="38"
        cy="54"
        r="7"
        className="fill-foreground stroke-background"
        strokeWidth="2.5"
      />
      <circle cx="38" cy="54" r="2.5" className="fill-background" />
      <circle
        cx="82"
        cy="54"
        r="7"
        className="fill-foreground stroke-background"
        strokeWidth="2.5"
      />
      <circle cx="82" cy="54" r="2.5" className="fill-background" />
    </svg>
  )
}
