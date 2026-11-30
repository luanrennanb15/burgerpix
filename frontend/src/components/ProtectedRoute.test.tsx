import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import type { User } from '../api/types'
import { AuthContext } from '../auth/useAuth'
import { ProtectedRoute } from './common'

function renderAs(user: User | null) {
  return render(
    <AuthContext.Provider value={{ user, isAuthenticated: user !== null, signIn: () => {}, signOut: () => {} }}>
      <MemoryRouter initialEntries={['/operador']}>
        <Routes>
          <Route
            path="/operador"
            element={
              <ProtectedRoute requiredRole="operator">
                <p>Conteúdo do operador</p>
              </ProtectedRoute>
            }
          />
          <Route path="/entrar" element={<p>Tela de login</p>} />
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  )
}

describe('ProtectedRoute com papel', () => {
  it('manda para o login quem não está logado', () => {
    renderAs(null)
    expect(screen.getByText('Tela de login')).toBeInTheDocument()
  })

  it('bloqueia clientes', () => {
    renderAs({ id: '1', name: 'Ana', email: 'ana@teste.com', role: 'customer' })
    expect(screen.getByText('Acesso restrito')).toBeInTheDocument()
    expect(screen.queryByText('Conteúdo do operador')).not.toBeInTheDocument()
  })

  it('libera operadores', () => {
    renderAs({ id: '2', name: 'Op', email: 'op@teste.com', role: 'operator' })
    expect(screen.getByText('Conteúdo do operador')).toBeInTheDocument()
  })
})
