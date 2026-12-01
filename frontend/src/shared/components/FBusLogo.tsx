import { cn } from '@/shared/lib/utils'

interface FBusLogoProps {
  size?: 'sm' | 'md' | 'lg'
  className?: string
}

const SIZE_CLASSES = {
  sm: 'size-8 rounded-xl',
  md: 'size-10 rounded-xl',
  lg: 'size-14 rounded-2xl',
} as const

/**
 * Logo xe bus tối giản, dễ thương của F-BUS (dùng biến màu theme, không hardcode màu).
 */
export function FBusLogo({ size = 'md', className }: FBusLogoProps) {
  return (
    <span
      className={cn(
        'inline-flex shrink-0 items-center justify-center bg-primary text-primary-foreground shadow-xs',
        SIZE_CLASSES[size],
        className,
      )}
      aria-hidden="true"
    >
      <svg viewBox="0 0 48 48" fill="none" className="size-full p-1">
        {/* Biển nóc xe nhỏ xinh */}
        <rect
          x="18.5"
          y="5.5"
          width="11"
          height="2.8"
          rx="1.4"
          fill="currentColor"
          opacity="0.75"
        />
        {/* Tai gương chiếu hậu hai bên */}
        <rect x="5" y="17" width="3" height="7" rx="1.5" fill="currentColor" opacity="0.65" />
        <rect x="40" y="17" width="3" height="7" rx="1.5" fill="currentColor" opacity="0.65" />
        {/* Thân xe bo tròn mềm mại */}
        <rect x="9.5" y="10" width="29" height="25.5" rx="7.5" fill="currentColor" />
        {/* Kính chắn gió rộng */}
        <rect x="13.2" y="13.8" width="21.6" height="11.2" rx="3.8" className="fill-primary" />
        {/* Ánh phản chiếu nhẹ trên kính */}
        <path
          d="M16.6 21.2L20.4 16.4"
          stroke="currentColor"
          strokeWidth="1.7"
          strokeLinecap="round"
          opacity="0.45"
        />
        <path
          d="M21 21.2L23.2 18.4"
          stroke="currentColor"
          strokeWidth="1.7"
          strokeLinecap="round"
          opacity="0.3"
        />
        {/* Hai đèn pha tròn đáng yêu */}
        <circle cx="16.5" cy="29.8" r="2.3" className="fill-primary" />
        <circle cx="31.5" cy="29.8" r="2.3" className="fill-primary" />
        {/* Nụ cười nhỏ phía trước xe */}
        <path
          d="M21.2 30.3C22.4 31.7 25.6 31.7 26.8 30.3"
          className="stroke-primary"
          strokeWidth="1.8"
          strokeLinecap="round"
        />
        {/* Hai bánh xe gọn gàng */}
        <rect x="13.5" y="34.5" width="5.5" height="5.5" rx="2.75" fill="currentColor" />
        <rect x="29" y="34.5" width="5.5" height="5.5" rx="2.75" fill="currentColor" />
      </svg>
    </span>
  )
}
