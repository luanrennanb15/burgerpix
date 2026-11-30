import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/endpoints'
import { EmptyState, ErrorState, Loading, StatusBadge } from '../components/common'
import { formatBRL, formatDateTime } from '../lib/format'
import { orderStatusInfo } from '../lib/status'
import styles from './OrdersPage.module.css'

export function OrdersPage() {
  const [page, setPage] = useState(1)
  const orders = useQuery({
    queryKey: ['orders', page],
    queryFn: () => api.listOrders(page),
    placeholderData: keepPreviousData,
  })

  return (
    <div className="page">
      <h1 className={styles.title}>Meus pedidos</h1>

      {orders.isPending && <Loading>Carregando seus pedidos…</Loading>}
      {orders.isError && <ErrorState error={orders.error} onRetry={() => orders.refetch()} />}

      {orders.data && orders.data.totalItems === 0 && (
        <EmptyState title="Você ainda não fez pedidos">
          <p>Quando você fechar uma comanda, ela aparece aqui com o status do pagamento.</p>
          <Link to="/" className="btn">
            Ver cardápio
          </Link>
        </EmptyState>
      )}

      {orders.data && orders.data.totalItems > 0 && (
        <>
          <ul className={styles.list}>
            {orders.data.items.map((order) => {
              const status = orderStatusInfo[order.status]
              return (
                <li key={order.id}>
                  <Link to={`/pedidos/${order.id}`} className={styles.row}>
                    <span className={styles.code}>{order.code}</span>
                    <span className={styles.when}>
                      {formatDateTime(order.createdAt)}, {order.itemsCount} {order.itemsCount === 1 ? 'item' : 'itens'}
                    </span>
                    <StatusBadge tone={status.tone}>{status.label}</StatusBadge>
                    <span className={styles.total}>{formatBRL(order.total)}</span>
                  </Link>
                </li>
              )
            })}
          </ul>

          {orders.data.totalPages > 1 && (
            <nav className={styles.pager} aria-label="Paginação">
              <button
                type="button"
                className="btn btn--ghost"
                disabled={page <= 1 || orders.isFetching}
                onClick={() => setPage((p) => p - 1)}
              >
                Mais recentes
              </button>
              <span>
                Página {orders.data.page} de {orders.data.totalPages}
              </span>
              <button
                type="button"
                className="btn btn--ghost"
                disabled={page >= orders.data.totalPages || orders.isFetching}
                onClick={() => setPage((p) => p + 1)}
              >
                Mais antigos
              </button>
            </nav>
          )}
        </>
      )}
    </div>
  )
}
