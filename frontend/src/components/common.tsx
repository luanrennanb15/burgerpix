import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import { errorMessage } from '../api/client'
import type { UserRole } from '../api/types'
import { useAuth } from '../auth/useAuth'
import type { Tone } from '../lib/status'
import styles from './common.module.css'

export function StatusBadge({ tone, children }: { tone: Tone; children: ReactNode }) {
  return (
    <span className={styles.badge} data-tone={tone}>
      {children}
    </span>
  )
}

export function Loading({ children = 'Carregando…' }: { children?: ReactNode }) {
  return (
    <div className={styles.loading} role="status">
      <span className={styles.spinner} aria-hidden="true" />
      {children}
    </div>
  )
}

export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  return (
    <div className={styles.state} role="alert">
      <h2>Não deu para carregar</h2>
      <p>{errorMessage(error)}</p>
      {onRetry && (
        <button type="button" className="btn" onClick={onRetry}>
          Tentar de novo
        </button>
      )}
    </div>
  )
}

export function EmptyState({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className={styles.state}>
      <h2>{title}</h2>
      {children}
    </div>
  )
}

/**
 * Exige login (e, opcionalmente, um papel). Esconder telas no front é só conveniência:
 * quem garante a permissão de verdade é a API, que responde 401/403.
 */
export function ProtectedRoute({ children, requiredRole }: { children: ReactNode; requiredRole?: UserRole }) {
  const { isAuthenticated, user } = useAuth()
  const location = useLocation()

  if (!isAuthenticated) {
    const redirect = encodeURIComponent(location.pathname + location.search)
    return <Navigate to={`/entrar?redirect=${redirect}`} replace />
  }

  if (requiredRole && user?.role !== requiredRole) {
    return (
      <div className="page">
        <EmptyState title="Acesso restrito">
          <p>Esta área é só para operadores da loja.</p>
        </EmptyState>
      </div>
    )
  }

  return children
}

interface FieldProps {
  id: string
  label: string
  error?: string
  hint?: string
  children: ReactNode
}

/** Rótulo + campo + dica/erro, com aria-describedby ligando o erro ao campo para leitores de tela. */
export function Field({ id, label, error, hint, children }: FieldProps) {
  return (
    <div className="field" data-invalid={error ? 'true' : 'false'}>
      <label htmlFor={id}>{label}</label>
      {children}
      {error ? (
        <p className="field-error" id={`${id}-error`}>
          {error}
        </p>
      ) : (
        hint && (
          <p className="field-hint" id={`${id}-hint`}>
            {hint}
          </p>
        )
      )}
    </div>
  )
}
