export type UserRole = 'STUDENT' | 'COORDINATOR' | 'ADMIN'

export interface AuthUser {
  id: string
  fullName: string
  email: string
  role: UserRole
}

export interface AuthSession {
  accessToken: string
  expiresAt: string
  user: AuthUser
}

export const ROLE_LABELS: Record<UserRole, string> = {
  STUDENT: 'Sinh viên',
  COORDINATOR: 'Điều phối viên',
  ADMIN: 'Quản trị viên',
}

export const ROLE_HOME_PATH: Record<UserRole, string> = {
  STUDENT: '/trips',
  ADMIN: '/admin/stops',
  COORDINATOR: '/coordinator',
}

export function isUserRole(value: unknown): value is UserRole {
  return value === 'STUDENT' || value === 'COORDINATOR' || value === 'ADMIN'
}
