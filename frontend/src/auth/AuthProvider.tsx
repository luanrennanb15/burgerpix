import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { toast } from 'sonner'
import { configureApiClient } from '../api/client'
import type { AuthResponse, User } from '../api/types'
import { AuthContext, type AuthContextValue } from './useAuth'

interface Session {
  token: string
  expiresAt: string
  user: User
}

const STORAGE_KEY = 'burgerpix.session'

function loadSession(): Session | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const session = JSON.parse(raw) as Session
    if (!session.token || new Date(session.expiresAt).getTime() <= Date.now()) {
      localStorage.removeItem(STORAGE_KEY)
      return null
    }
    return session
  } catch {
    return null
  }
}

// O token fica num nível de módulo para o cliente HTTP já tê-lo na primeira requisição,
// antes mesmo dos efeitos do React rodarem.
let currentSession: Session | null = loadSession()
const sessionExpiredListeners = new Set<() => void>()

configureApiClient({
  getToken: () => {
    if (currentSession && new Date(currentSession.expiresAt).getTime() <= Date.now()) {
      return null
    }
    return currentSession?.token ?? null
  },
  onUnauthorized: () => sessionExpiredListeners.forEach((listener) => listener()),
})

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(currentSession)
  const queryClient = useQueryClient()

  const persist = useCallback((next: Session | null) => {
    currentSession = next
    if (next) {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(next))
    } else {
      localStorage.removeItem(STORAGE_KEY)
    }
    setSession(next)
  }, [])

  const signIn = useCallback(
    (auth: AuthResponse) => persist({ token: auth.token, expiresAt: auth.expiresAt, user: auth.user }),
    [persist],
  )

  const signOut = useCallback(() => {
    persist(null)
    queryClient.removeQueries({ queryKey: ['orders'] })
  }, [persist, queryClient])

  useEffect(() => {
    const onExpired = () => {
      if (!currentSession) return
      signOut()
      toast.error('Sua sessão expirou. Entre de novo para continuar.')
    }
    sessionExpiredListeners.add(onExpired)
    return () => {
      sessionExpiredListeners.delete(onExpired)
    }
  }, [signOut])

  const value = useMemo<AuthContextValue>(
    () => ({ user: session?.user ?? null, isAuthenticated: session !== null, signIn, signOut }),
    [session, signIn, signOut],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
