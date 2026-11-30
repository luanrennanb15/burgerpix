import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { QRCodeSVG } from 'qrcode.react'
import { useEffect, useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { ApiError, errorMessage } from '../api/client'
import { api } from '../api/endpoints'
import type { Order, Payment, PaymentStatus, SimulationAction } from '../api/types'
import { EmptyState, ErrorState, Loading } from '../components/common'
import { StampArea, Ticket, TicketHead, TicketLines, TicketRule, TicketTotals } from '../components/Ticket'
import { useCountdown } from '../hooks/useCountdown'
import { formatCountdown, formatDateTime, formatTime } from '../lib/format'
import { eventSourceLabel, paymentStatusInfo } from '../lib/status'
import styles from './OrderPage.module.css'

const POLL_INTERVAL_MS = 3000

export function OrderPage() {
  const { orderId = '' } = useParams()
  const queryClient = useQueryClient()

  const order = useQuery({
    queryKey: ['order', orderId],
    queryFn: () => api.getOrder(orderId),
    // Enquanto o Pix está pendente, consulta a API a cada 3 s para pegar a mudança de status.
    refetchInterval: (query) => (query.state.data?.currentPayment?.status === 'pending' ? POLL_INTERVAL_MS : false),
  })
  const config = useQuery({ queryKey: ['config'], queryFn: api.config, staleTime: Infinity })

  const animateStamp = useStatusChangeFeedback(order.data?.currentPayment?.status)

  const updateOrder = (next: Order) => {
    queryClient.setQueryData(['order', orderId], next)
    queryClient.invalidateQueries({ queryKey: ['orders'] })
  }

  if (order.isPending) {
    return (
      <div className="page">
        <Loading>Carregando pedido…</Loading>
      </div>
    )
  }

  if (order.isError) {
    return (
      <div className="page">
        {order.error instanceof ApiError && order.error.status === 404 ? (
          <EmptyState title="Pedido não encontrado">
            <p>Confira o link ou veja a lista dos seus pedidos.</p>
            <Link to="/pedidos" className="btn">
              Meus pedidos
            </Link>
          </EmptyState>
        ) : (
          <ErrorState error={order.error} onRetry={() => order.refetch()} />
        )}
      </div>
    )
  }

  const data = order.data
  const payment = data.currentPayment
  const isPending = payment?.status === 'pending'

  return (
    <div className="page">
      {/* No desktop a comanda fica fixa à esquerda; no celular a ordem é status, comanda (com o QR), ações e resto. */}
      <div className={styles.layout}>
        <div className={styles.summaryArea}>
          <StatusSummary order={data} />
        </div>
        <div className={styles.ticketArea}>
          <OrderTicket order={data} animateStamp={animateStamp} />
        </div>
        <div className={styles.actionsArea}>
          <OrderActions order={data} onUpdated={updateOrder} />
        </div>
        {config.data?.simulationEnabled && isPending && payment.gatewayId && (
          <div className={styles.sandboxArea}>
            <SandboxPanel
              payment={payment}
              onDone={() => queryClient.invalidateQueries({ queryKey: ['order', orderId] })}
            />
          </div>
        )}
        <div className={styles.historyArea}>
          <PaymentHistory payments={data.payments} />
        </div>
      </div>
    </div>
  )
}

/** Avisa (toast + carimbo animado) quando o status muda com a página aberta. */
function useStatusChangeFeedback(status: PaymentStatus | undefined): boolean {
  const previous = useRef<PaymentStatus | undefined>(undefined)
  const [animate, setAnimate] = useState(false)

  useEffect(() => {
    if (previous.current === 'pending' && status && status !== 'pending') {
      setAnimate(true)
      if (status === 'approved') toast.success('Pagamento aprovado. Seu pedido foi para a chapa!')
      else if (status === 'declined') toast.error('O pagamento foi recusado.')
      else if (status === 'expired') toast.error('O Pix expirou antes do pagamento.')
    }
    previous.current = status
  }, [status])

  return animate
}

function OrderTicket({ order, animateStamp }: { order: Order; animateStamp: boolean }) {
  const payment = order.currentPayment
  const stampInfo =
    order.status === 'cancelled'
      ? { stamp: 'CANCELADO', tone: 'muted' as const }
      : payment
        ? paymentStatusInfo[payment.status]
        : undefined

  return (
    <Ticket label={`Comanda do pedido ${order.code}`}>
      <TicketHead
        meta={
          <>
            Pedido {order.code}
            <br />
            {formatDateTime(order.createdAt)}
          </>
        }
      />
      <TicketRule />
      <StampArea stamp={stampInfo?.stamp} tone={stampInfo?.tone} animate={animateStamp}>
        <TicketLines
          lines={order.items.map((i) => ({
            key: i.productId,
            quantity: i.quantity,
            name: i.productName,
            total: i.lineTotal,
          }))}
        />
        <TicketRule />
        <TicketTotals
          subtotal={order.subtotal}
          deliveryFee={order.deliveryType === 'delivery' ? order.deliveryFee : null}
          total={order.total}
        />
      </StampArea>
      <TicketRule />
      <p className={styles.delivery}>
        {order.deliveryType === 'delivery' ? `Entrega: ${order.address}` : 'Retirada no balcão'}
        {order.notes && (
          <>
            <br />
            Obs.: {order.notes}
          </>
        )}
      </p>
      {payment?.status === 'pending' && payment.pixCode && (
        <>
          <TicketRule />
          <PixBlock payment={payment} />
        </>
      )}
    </Ticket>
  )
}

function PixBlock({ payment }: { payment: Payment }) {
  const secondsLeft = useCountdown(payment.expiresAt, true)
  const pixCode = payment.pixCode ?? ''

  async function copy() {
    try {
      await navigator.clipboard.writeText(pixCode)
      toast.success('Código Pix copiado.')
    } catch {
      toast.error('Não foi possível copiar. Selecione o código e copie manualmente.')
    }
  }

  return (
    <div className={styles.pix}>
      <p className={styles.pixTitle}>Pague com Pix</p>
      <div className={styles.qr}>
        <QRCodeSVG value={pixCode} size={168} level="M" bgColor="#fffef8" fgColor="#2b1c12" title="QR Code do Pix" />
      </div>
      <p className={styles.countdown} data-urgent={secondsLeft < 120}>
        {secondsLeft > 0 ? `Expira em ${formatCountdown(secondsLeft)}` : 'Prazo encerrado, atualizando…'}
      </p>
      <label htmlFor="pix-code" className={styles.copyLabel}>
        Pix copia e cola
      </label>
      <div className={styles.copyRow}>
        <input id="pix-code" readOnly value={pixCode} onFocus={(e) => e.currentTarget.select()} />
        <button type="button" onClick={copy}>
          Copiar
        </button>
      </div>
    </div>
  )
}

function StatusSummary({ order }: { order: Order }) {
  const payment = order.currentPayment
  let title: string
  let text: string

  if (order.status === 'cancelled') {
    title = 'Pedido cancelado'
    text = 'Este pedido foi cancelado e a cobrança Pix foi encerrada.'
  } else if (order.status === 'paid') {
    title = 'Pagamento aprovado'
    text =
      order.deliveryType === 'delivery'
        ? `Seu pedido foi para a chapa e sai para entrega em seguida.`
        : `Seu pedido foi para a chapa. Retire no balcão informando o código ${order.code}.`
  } else if (payment?.status === 'pending') {
    title = 'Aguardando o Pix'
    text = 'Escaneie o QR Code ou use o Pix copia e cola. Esta página se atualiza sozinha quando o pagamento for confirmado.'
  } else {
    title = 'O pagamento não foi concluído'
    const reason =
      payment?.status === 'declined'
        ? 'O pagamento foi recusado.'
        : payment?.status === 'expired'
          ? 'O Pix expirou antes do pagamento.'
          : (payment?.failureReason ?? 'Não foi possível gerar o Pix.')
    text = `${reason} Você pode gerar um novo Pix para este mesmo pedido.`
  }

  return (
    <section className={styles.statusBlock} aria-live="polite">
      <h1>{title}</h1>
      <p className={styles.lead}>{text}</p>
    </section>
  )
}

function OrderActions({ order, onUpdated }: { order: Order; onUpdated: (order: Order) => void }) {
  const [confirmingCancel, setConfirmingCancel] = useState(false)

  const retry = useMutation({
    mutationFn: () => api.retryPayment(order.id),
    onSuccess: (next) => {
      onUpdated(next)
      if (next.currentPayment?.status === 'failed') toast.error('Ainda não foi possível gerar o Pix. Tente de novo em instantes.')
      else toast.success('Novo Pix gerado.')
    },
    onError: (error) => toast.error(errorMessage(error)),
  })

  const cancel = useMutation({
    mutationFn: () => api.cancelOrder(order.id),
    onSuccess: (next) => {
      setConfirmingCancel(false)
      onUpdated(next)
      toast.success('Pedido cancelado.')
    },
    onError: (error) => toast.error(errorMessage(error)),
  })

  if (!order.canRetryPayment && !order.canCancel) {
    return (
      <div className={styles.actions}>
        <Link to="/" className="btn btn--ghost">
          Fazer outro pedido
        </Link>
        <Link to="/pedidos" className="link-button">
          Ver meus pedidos
        </Link>
      </div>
    )
  }

  if (confirmingCancel) {
    return (
      <div className={styles.confirm} role="alertdialog" aria-labelledby="cancel-title">
        <p id="cancel-title">
          <strong>Cancelar o pedido {order.code}?</strong> A cobrança Pix também será cancelada.
        </p>
        <div className={styles.actions}>
          <button type="button" className="btn btn--danger" onClick={() => cancel.mutate()} disabled={cancel.isPending}>
            {cancel.isPending ? 'Cancelando…' : 'Cancelar pedido'}
          </button>
          <button type="button" className="btn btn--ghost" onClick={() => setConfirmingCancel(false)}>
            Manter pedido
          </button>
        </div>
      </div>
    )
  }

  return (
    <div className={styles.actions}>
      {order.canRetryPayment && (
        <button type="button" className="btn" onClick={() => retry.mutate()} disabled={retry.isPending}>
          {retry.isPending ? 'Gerando…' : 'Gerar novo Pix'}
        </button>
      )}
      {order.canCancel && (
        <button type="button" className="link-button" onClick={() => setConfirmingCancel(true)}>
          Cancelar pedido
        </button>
      )}
    </div>
  )
}

function SandboxPanel({ payment, onDone }: { payment: Payment; onDone: () => void }) {
  const simulate = useMutation({
    mutationFn: (action: SimulationAction) => api.simulatePayment(payment.id, action),
    onSuccess: onDone,
    onError: (error) => toast.error(errorMessage(error)),
  })

  const sync = useMutation({
    mutationFn: () => api.syncPayment(payment.id),
    onSuccess: (result) => {
      onDone()
      toast.info(`Consulta feita no gateway: ${paymentStatusInfo[result.status].label.toLowerCase()}.`)
    },
    onError: (error) => toast.error(errorMessage(error)),
  })

  const busy = simulate.isPending || sync.isPending

  return (
    <section className={styles.sandbox} aria-labelledby="sandbox-title">
      <h2 id="sandbox-title">Ambiente de testes</h2>
      <p>
        Este Pix foi gerado no staging do Juntos Se Faz e não pode ser pago de verdade. Escolha qual resposta o gateway
        deve dar:
      </p>
      <div className={styles.sandboxButtons}>
        <button type="button" className="btn btn--success" disabled={busy} onClick={() => simulate.mutate('approve')}>
          Aprovar pagamento
        </button>
        <button type="button" className="btn btn--danger" disabled={busy} onClick={() => simulate.mutate('decline')}>
          Recusar pagamento
        </button>
        <button type="button" className="btn btn--ghost" disabled={busy} onClick={() => simulate.mutate('expire')}>
          Expirar Pix
        </button>
      </div>
      <button type="button" className="link-button" disabled={busy} onClick={() => sync.mutate()}>
        {sync.isPending ? 'Consultando…' : 'Consultar status no gateway'}
      </button>
    </section>
  )
}

function PaymentHistory({ payments }: { payments: Payment[] }) {
  // Pagamentos chegam do mais novo para o mais antigo; numeramos as tentativas em ordem cronológica.
  const attempts = [...payments].reverse()
  const events = attempts
    .flatMap((p, index) => p.events.map((e) => ({ ...e, attempt: index + 1 })))
    .sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime())

  if (events.length === 0) return null

  return (
    <section className={styles.history} aria-labelledby="history-title">
      <h2 id="history-title">Histórico do pagamento</h2>
      <ol className={styles.events}>
        {events.map((event, index) => (
          <li key={index} className={styles.event}>
            <time className={styles.eventTime} dateTime={event.createdAt}>
              {formatTime(event.createdAt)}
            </time>
            <span className={styles.eventTitle}>
              {event.fromStatus === null ? 'Pagamento iniciado' : paymentStatusInfo[event.toStatus].label}
              {attempts.length > 1 && ` (tentativa ${event.attempt})`}
            </span>
            <span className={styles.eventDetail}>
              {eventSourceLabel[event.source]}
              {event.detail && `: ${event.detail}`}
            </span>
          </li>
        ))}
      </ol>
    </section>
  )
}
