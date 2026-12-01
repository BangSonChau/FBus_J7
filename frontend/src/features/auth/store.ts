import { isUserRole, type AuthSession } from './types'

const STORAGE_KEY = 'fbus.auth.session'

type Listener = () => void

const listeners = new Set<Listener>()

function isExpired(expiresAt: string): boolean {
  const timestamp = Date.parse(expiresAt)
  if (Number.isNaN(timestamp)) return false
  return timestamp <= Date.now()
}

function readInitialSession(): AuthSession | null {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const parsed: unknown = JSON.parse(raw)
    if (typeof parsed !== 'object' || parsed === null) return null

    const candidate = parsed as Partial<AuthSession>
    if (
      typeof candidate.accessToken !== 'string' ||
      !candidate.accessToken ||
      typeof candidate.expiresAt !== 'string' ||
      typeof candidate.user !== 'object' ||
      candidate.user === null ||
      typeof candidate.user.id !== 'string' ||
      typeof candidate.user.fullName !== 'string' ||
      typeof candidate.user.email !== 'string' ||
      !isUserRole(candidate.user.role)
    ) {
      window.localStorage.removeItem(STORAGE_KEY)
      return null
    }

    if (isExpired(candidate.expiresAt)) {
      window.localStorage.removeItem(STORAGE_KEY)
      return null
    }

    return {
      accessToken: candidate.accessToken,
      expiresAt: candidate.expiresAt,
      user: {
        id: candidate.user.id,
        fullName: candidate.user.fullName,
        email: candidate.user.email,
        role: candidate.user.role,
      },
    }
  } catch {
    return null
  }
}

let currentSession: AuthSession | null = typeof window === 'undefined' ? null : readInitialSession()

function emit() {
  for (const listener of listeners) {
    listener()
  }
}

export const authStore = {
  getSession(): AuthSession | null {
    if (currentSession && isExpired(currentSession.expiresAt)) {
      currentSession = null
      try {
        window.localStorage.removeItem(STORAGE_KEY)
      } catch {
        // ignore storage errors
      }
      emit()
    }
    return currentSession
  },

  getAccessToken(): string | null {
    return this.getSession()?.accessToken ?? null
  },

  setSession(session: AuthSession): void {
    currentSession = session
    try {
      window.localStorage.setItem(STORAGE_KEY, JSON.stringify(session))
    } catch {
      // ignore storage quota errors
    }
    emit()
  },

  clearSession(): void {
    if (currentSession === null) return
    currentSession = null
    try {
      window.localStorage.removeItem(STORAGE_KEY)
    } catch {
      // ignore storage errors
    }
    emit()
  },

  subscribe(listener: Listener): () => void {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },
}
