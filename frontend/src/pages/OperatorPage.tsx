import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { toast } from 'sonner'
import { errorMessage } from '../api/client'
import { api } from '../api/endpoints'
import type { OperatorPayment, SimulationAction } from '../api/types'
import { EmptyState, ErrorState, Loading, StatusBadge } from '../components/common'
import { formatBRL, formatTime } from '../lib/format'
import { paymentStatusInfo } from '../lib/status'
import styles from './OperatorPage.module.css'

const ACTION_DONE: Record<SimulationAction, string> = {
  approve: 'aprovado',
  decline: 'recusado',
  expire: 'expirado',
}

/**
 * Painel do operador: faz o papel do banco no ambiente de testes.
 * Só aparece para o papel Operador, e a API também bloqueia clientes (403).
 */
export function OperatorPage() {
  const [onlyPending, setOnlyPending] = useState(true)
  const queryClient = useQueryClient()

  const payments = useQuery({
    queryKey: ['operator-payments', onlyPending],
    queryFn: () => api.operatorPayments(onlyPending),
    refetchInterval: 5000,
  })

  const refresh = () => queryClient.invalidateQueries({ queryKey: ['operator-payments'] })

  return (
    <div className="page">
      <header className={styles.header}>
        <h1>Painel do operador</h1>
        <p className={styles.lead}>
          No ambiente de testes, o Pix não pode ser pago por um banco de verdade. Aqui você faz o papel do banco: escolhe
          a resposta que o gateway Juntos Se Faz deve dar para cada cobrança. Em produção, essa confirmação chegaria
          sozinha pelo webhook do gateway.
        </p>
      </header>

      <div className={styles.filters} role="group" aria-label="Filtrar pagamentos">
        <button type="button" className="btn btn--ghost" aria-pressed={onlyPending} onClick={() => setOnlyPending(true)}>
          Pendentes
        </button>
        <button type="button" className="btn btn--ghost" aria-pressed={!onlyPending} onClick={() => setOnlyPending(false)}>
          Todos
        </button>
      </div>

      {payments.isPending && <Loading>Carregando pagamentos…</Loading>}
      {payments.isError && <ErrorState error={payments.error} onRetry={() => payments.refetch()} />}
      {payments.data && payments.data.length === 0 && (
        <EmptyState title={onlyPending ? 'Nenhum Pix aguardando pagamento' : 'Nenhum pagamento ainda'}>
          <p>Quando um cliente fechar um pedido, o Pix dele aparece aqui. A lista se atualiza sozinha.</p>
        </EmptyState>
      )}
      {payments.data && payments.data.length > 0 && (
        <ul className={styles.list}>
          {payments.data.map((payment) => (
            <PaymentRow key={payment.id} payment={payment} onChanged={refresh} />
          ))}
        </ul>
      )}
    </div>
  )
}

function PaymentRow({ payment, onChanged }: { payment: OperatorPayment; onChanged: () => void }) {
  const status = paymentStatusInfo[payment.status]

  const simulate = useMutation({
    mutationFn: (action: SimulationAction) => api.operatorSimulate(payment.id, action),
    onSuccess: (_, action) => {
      toast.success(`Pagamento do pedido ${payment.orderCode} ${ACTION_DONE[action]}.`)
      onChanged()
    },
    onError: (error) => toast.error(errorMessage(error)),
  })

  const sync = useMutation({
    mutationFn: () => api.operatorSync(payment.id),
    onSuccess: (result) => {
      toast.info(`Gateway consultado: ${paymentStatusInfo[result.status].label.toLowerCase()}.`)
      onChanged()
    },
    onError: (error) => toast.error(errorMessage(error)),
  })

  const busy = simulate.isPending || sync.isPending
  const canAct = payment.status === 'pending' && payment.gatewayId !== null

  return (
    <li className={styles.row}>
      <span className={styles.code}>{payment.orderCode}</span>
      <span className={styles.customer}>
        <span>{payment.customerName}</span>
        <span className={styles.meta}>
          Criado às {formatTime(payment.createdAt)}
          {payment.status === 'pending' && `, vence às ${formatTime(payment.expiresAt)}`}
        </span>
      </span>
      <span className={styles.amount}>{formatBRL(payment.amount)}</span>
      <span className={styles.actions}>
        {canAct ? (
          <>
            <button type="button" className="btn btn--success" disabled={busy} onClick={() => simulate.mutate('approve')}>
              Aprovar
            </button>
            <button type="button" className="btn btn--danger" disabled={busy} onClick={() => simulate.mutate('decline')}>
              Recusar
            </button>
            <button type="button" className="btn btn--ghost" disabled={busy} onClick={() => simulate.mutate('expire')}>
              Expirar
            </button>
            <button type="button" className="link-button" disabled={busy} onClick={() => sync.mutate()}>
              Consultar no gateway
            </button>
          </>
        ) : (
          <StatusBadge tone={status.tone}>{status.label}</StatusBadge>
        )}
      </span>
    </li>
  )
}
