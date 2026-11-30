import type { OrderStatus, PaymentEventSource, PaymentStatus, ProductCategory } from '../api/types'

export type Tone = 'waiting' | 'success' | 'danger' | 'muted'

export const orderStatusInfo: Record<OrderStatus, { label: string; tone: Tone }> = {
  awaitingPayment: { label: 'Aguardando pagamento', tone: 'waiting' },
  paid: { label: 'Pago', tone: 'success' },
  paymentFailed: { label: 'Pagamento não concluído', tone: 'danger' },
  cancelled: { label: 'Cancelado', tone: 'muted' },
  refunded: { label: 'Estornado', tone: 'muted' },
}

/** stamp: texto do carimbo na comanda (carimbo de borracha é sempre em maiúsculas). */
export const paymentStatusInfo: Record<PaymentStatus, { label: string; tone: Tone; stamp?: string }> = {
  pending: { label: 'Aguardando pagamento', tone: 'waiting' },
  approved: { label: 'Pagamento aprovado', tone: 'success', stamp: 'PAGO' },
  declined: { label: 'Pagamento recusado', tone: 'danger', stamp: 'RECUSADO' },
  failed: { label: 'Falha ao gerar o Pix', tone: 'danger', stamp: 'FALHOU' },
  expired: { label: 'Pix expirado', tone: 'muted', stamp: 'EXPIRADO' },
  cancelled: { label: 'Cancelado', tone: 'muted', stamp: 'CANCELADO' },
  refunded: { label: 'Estornado', tone: 'muted', stamp: 'ESTORNADO' },
}

export const eventSourceLabel: Record<PaymentEventSource, string> = {
  api: 'BurgerPix',
  gateway: 'Gateway',
  webhook: 'Webhook do gateway',
  simulation: 'Simulação de teste',
  expirationJob: 'Prazo do Pix',
  customer: 'Você',
}

export const categoryLabel: Record<ProductCategory, string> = {
  burger: 'Lanches',
  side: 'Acompanhamentos',
  drink: 'Bebidas',
  dessert: 'Sobremesas',
}

export const categoryOrder: ProductCategory[] = ['burger', 'side', 'drink', 'dessert']
