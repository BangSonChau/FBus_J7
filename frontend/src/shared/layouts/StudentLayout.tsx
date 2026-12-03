import { Bell, MapPinned, Search, Ticket } from 'lucide-react'
import { AppShell, type NavItem } from './AppShell'

const STUDENT_NAV_ITEMS: NavItem[] = [
  { to: '/trips', label: 'Tra cứu chuyến', icon: <Search className="size-4" /> },
  { to: '/journey', label: 'Gợi ý hành trình', icon: <MapPinned className="size-4" /> },
  { to: '/my-tickets', label: 'Vé của tôi', icon: <Ticket className="size-4" /> },
  { to: '/notifications', label: 'Thông báo', icon: <Bell className="size-4" /> },
]

export function StudentLayout() {
  return <AppShell navItems={STUDENT_NAV_ITEMS} />
}
