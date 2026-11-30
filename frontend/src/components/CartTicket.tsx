import type { ReactNode } from 'react'
import { estimateDeliveryFee, FREE_DELIVERY_FROM } from '../cart/cartLogic'
import { useCart } from '../cart/useCart'
import { formatBRL } from '../lib/format'
import { Ticket, TicketEmpty, TicketHead, TicketLines, TicketNote, TicketRule, TicketTotals } from './Ticket'

interface Props {
  /** Na tela do cardápio ainda não sabemos se é entrega; no checkout, sabemos. */
  deliveryType?: 'pickup' | 'delivery'
  footer?: ReactNode
}

export function CartTicket({ deliveryType, footer }: Props) {
  const { items, subtotal } = useCart()
  const deliveryFee = deliveryType ? estimateDeliveryFee(deliveryType, subtotal) : null
  const total = subtotal + (deliveryFee ?? 0)
  const missingForFreeDelivery = FREE_DELIVERY_FROM - subtotal

  return (
    <Ticket label="Sua comanda">
      <TicketHead meta="Sua comanda" />
      <TicketRule />
      {items.length === 0 ? (
        <TicketEmpty>Nada por aqui ainda. Escolha um lanche no cardápio.</TicketEmpty>
      ) : (
        <>
          <TicketLines
            lines={items.map((i) => ({ key: i.productId, quantity: i.quantity, name: i.name, total: i.price * i.quantity }))}
          />
          <TicketRule />
          <TicketTotals
            subtotal={subtotal}
            deliveryFee={deliveryType === 'pickup' ? null : deliveryFee}
            total={total}
          />
          {deliveryType !== 'pickup' && missingForFreeDelivery > 0 && (
            <>
              <TicketRule />
              <TicketNote>Faltam {formatBRL(missingForFreeDelivery)} para a entrega sair grátis.</TicketNote>
            </>
          )}
        </>
      )}
      {footer && (
        <>
          <TicketRule />
          {footer}
        </>
      )}
    </Ticket>
  )
}
