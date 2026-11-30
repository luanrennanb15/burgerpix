import { Link, Outlet, Route, Routes } from 'react-router-dom'
import { Toaster } from 'sonner'
import { EmptyState, ProtectedRoute } from './components/common'
import { Header } from './components/Header'
import { LoginPage, RegisterPage } from './pages/AuthPages'
import { CheckoutPage } from './pages/CheckoutPage'
import { MenuPage } from './pages/MenuPage'
import { OperatorPage } from './pages/OperatorPage'
import { OrderPage } from './pages/OrderPage'
import { OrdersPage } from './pages/OrdersPage'

function Layout() {
  return (
    <>
      <Header />
      <main>
        <Outlet />
      </main>
      <Toaster
        position="bottom-right"
        richColors
        toastOptions={{ style: { fontFamily: 'var(--font-sans)', border: '2px solid var(--ink)' } }}
      />
    </>
  )
}

export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<MenuPage />} />
        <Route path="entrar" element={<LoginPage />} />
        <Route path="cadastro" element={<RegisterPage />} />
        <Route
          path="checkout"
          element={
            <ProtectedRoute>
              <CheckoutPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="pedidos"
          element={
            <ProtectedRoute>
              <OrdersPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="pedidos/:orderId"
          element={
            <ProtectedRoute>
              <OrderPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="operador"
          element={
            <ProtectedRoute requiredRole="operator">
              <OperatorPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="*"
          element={
            <div className="page">
              <EmptyState title="Página não encontrada">
                <p>Esse endereço não existe por aqui.</p>
                <Link to="/" className="btn">
                  Voltar ao cardápio
                </Link>
              </EmptyState>
            </div>
          }
        />
      </Route>
    </Routes>
  )
}
