import { Bell, Bus, CalendarPlus, MapPin, ShieldAlert } from 'lucide-react'
import { AppShell, type NavItem } from './AppShell'

const ADMIN_NAV_ITEMS: NavItem[] = [
  { to: '/admin/stops', label: 'Quản lý trạm', icon: <MapPin className="size-4" /> },
  { to: '/admin/vehicles', label: 'Đội xe', icon: <Bus className="size-4" /> },
  { to: '/admin/trips', label: 'Mở chuyến', icon: <CalendarPlus className="size-4" /> },
  { to: '/admin/violations', label: 'Vi phạm', icon: <ShieldAlert className="size-4" /> },
  { to: '/notifications', label: 'Thông báo', icon: <Bell className="size-4" /> },
]

export function AdminLayout() {
  return <AppShell navItems={ADMIN_NAV_ITEMS} />
}
