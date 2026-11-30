import { createContext, useContext } from 'react'
import type { AuthResponse, User } from '../api/types'

export interface AuthContextValue {
  user: User | null
  isAuthenticated: boolean
  signIn: (auth: AuthResponse) => void
  signOut: () => void
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth precisa estar dentro de <AuthProvider>')
  return context
}
