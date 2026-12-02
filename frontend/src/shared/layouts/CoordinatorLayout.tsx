import { Bell, ClipboardCheck } from 'lucide-react'
import { AppShell, type NavItem } from './AppShell'

const COORDINATOR_NAV_ITEMS: NavItem[] = [
  { to: '/coordinator', label: 'Điều phối chuyến', icon: <ClipboardCheck className="size-4" /> },
  { to: '/notifications', label: 'Thông báo', icon: <Bell className="size-4" /> },
]

export function CoordinatorLayout() {
  return <AppShell navItems={COORDINATOR_NAV_ITEMS} />
}
