import type { ReactNode } from 'react'
import { formatBRL } from '../lib/format'
import type { Tone } from '../lib/status'
import styles from './Ticket.module.css'

export function Ticket({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className={styles.wrap}>
      <section className={styles.ticket} aria-label={label}>
        {children}
      </section>
    </div>
  )
}

export function TicketHead({ title = 'BurgerPix', meta }: { title?: string; meta?: ReactNode }) {
  return (
    <header className={styles.head}>
      <p className={styles.shop}>{title}</p>
      {meta && <div className={styles.meta}>{meta}</div>}
    </header>
  )
}

export function TicketRule() {
  return <hr className={styles.rule} />
}

export interface TicketLine {
  key: string | number
  quantity: number
  name: string
  total: number
}

export function TicketLines({ lines }: { lines: TicketLine[] }) {
  return (
    <ul className={styles.lines}>
      {lines.map((line) => (
        <li key={line.key} className={styles.line}>
          <span className={styles.qty}>{line.quantity}x</span>
          <span>{line.name}</span>
          <span className={styles.price}>{formatBRL(line.total)}</span>
        </li>
      ))}
    </ul>
  )
}

export function TicketTotals({
  subtotal,
  deliveryFee,
  total,
  deliveryLabel = 'Entrega',
}: {
  subtotal: number
  deliveryFee: number | null
  total: number
  deliveryLabel?: string
}) {
  return (
    <div className={styles.totals}>
      <div className={styles.totalRow}>
        <span>Subtotal</span>
        <span>{formatBRL(subtotal)}</span>
      </div>
      {deliveryFee !== null && (
        <div className={styles.totalRow}>
          <span>{deliveryLabel}</span>
          <span>{deliveryFee === 0 ? 'grátis' : formatBRL(deliveryFee)}</span>
        </div>
      )}
      <div className={styles.grandTotal}>
        <span>Total</span>
        <span>{formatBRL(total)}</span>
      </div>
    </div>
  )
}

export function TicketNote({ children }: { children: ReactNode }) {
  return <p className={styles.note}>{children}</p>
}

export function TicketEmpty({ children }: { children: ReactNode }) {
  return <p className={styles.empty}>{children}</p>
}

/** Área da comanda sobre a qual o carimbo de status é aplicado. */
export function StampArea({
  stamp,
  tone,
  animate,
  children,
}: {
  stamp?: string
  tone?: Tone
  animate?: boolean
  children: ReactNode
}) {
  return (
    <div className={styles.stampArea}>
      {children}
      {stamp && (
        <span className={styles.stamp} data-tone={tone} data-animate={animate ? 'true' : 'false'} aria-hidden="true">
          {stamp}
        </span>
      )}
    </div>
  )
}
