import { useState } from 'react'
import { Bus, ExternalLink } from 'lucide-react'
import { Button } from '@/shared/components/ui/button'
import { buildTransitEmbedUrl, buildTransitLink, type LatLng } from '../journey'

interface TransitEmbedProps {
  origin: LatLng
  destination: LatLng
  label: string
}

/**
 * Phần xe buýt/metro do Google Maps hiển thị. Khung chỉ được tải sau khi sinh viên bấm nút;
 * đường dẫn mở Google Maps luôn hiện để dùng khi khung lỗi hoặc Google đổi định dạng nhúng.
 */
export function TransitEmbed({ origin, destination, label }: TransitEmbedProps) {
  const [open, setOpen] = useState(false)

  return (
    <div className="space-y-2">
      <div className="flex flex-wrap items-center gap-2">
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => setOpen((value) => !value)}
        >
          <Bus className="mr-1.5 size-3.5" aria-hidden="true" />
          {open ? 'Ẩn đường đi công cộng' : 'Xem đường đi công cộng'}
        </Button>
        <a
          href={buildTransitLink(origin, destination)}
          target="_blank"
          rel="noopener noreferrer"
          className="inline-flex items-center gap-1 text-xs font-medium text-primary underline-offset-2 hover:underline"
        >
          Mở trên Google Maps
          <ExternalLink className="size-3" aria-hidden="true" />
        </a>
      </div>
      {open && (
        <>
          <iframe
            title={label}
            src={buildTransitEmbedUrl(origin, destination)}
            loading="lazy"
            referrerPolicy="no-referrer"
            className="h-80 w-full rounded-xl border border-border"
          />
          <p className="text-xs text-muted-foreground">
            Thời gian do Google Maps hiển thị, chỉ để tham khảo.
          </p>
        </>
      )}
    </div>
  )
}
