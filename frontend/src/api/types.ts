// Tipos espelhando os DTOs da API .NET (enums chegam como strings camelCase).

export type ProductCategory = 'burger' | 'side' | 'drink' | 'dessert'
export type DeliveryType = 'pickup' | 'delivery'
export type OrderStatus = 'awaitingPayment' | 'paid' | 'paymentFailed' | 'cancelled' | 'refunded'
export type PaymentStatus =
  | 'pending'
  | 'approved'
  | 'declined'
  | 'failed'
  | 'expired'
  | 'cancelled'
  | 'refunded'
export type PaymentEventSource =
  | 'api'
  | 'gateway'
  | 'webhook'
  | 'simulation'
  | 'expirationJob'
  | 'customer'
export type SimulationAction = 'approve' | 'decline' | 'expire'
export type UserRole = 'customer' | 'operator'

export interface Product {
  id: number
  name: string
  description: string
  category: ProductCategory
  price: number
  tag: string | null
}

export interface User {
  id: string
  name: string
  email: string
  /** Sessões antigas (salvas antes dos papéis existirem) podem não ter o campo. */
  role?: UserRole
}

export interface AuthResponse {
  token: string
  expiresAt: string
  user: User
}

export interface OrderItem {
  productId: number
  productName: string
  unitPrice: number
  quantity: number
  lineTotal: number
}

export interface PaymentEvent {
  fromStatus: PaymentStatus | null
  toStatus: PaymentStatus
  source: PaymentEventSource
  detail: string | null
  createdAt: string
}

export interface Payment {
  id: string
  orderId: string
  method: string
  amount: number
  currency: string
  status: PaymentStatus
  gatewayId: string | null
  pixCode: string | null
  failureReason: string | null
  createdAt: string
  expiresAt: string
  paidAt: string | null
  events: PaymentEvent[]
}

export interface Order {
  id: string
  code: string
  status: OrderStatus
  customerName: string
  customerPhone: string
  deliveryType: DeliveryType
  address: string | null
  notes: string | null
  subtotal: number
  deliveryFee: number
  total: number
  createdAt: string
  updatedAt: string
  canRetryPayment: boolean
  canCancel: boolean
  items: OrderItem[]
  currentPayment: Payment | null
  payments: Payment[]
}

/** Linha do painel do operador. */
export interface OperatorPayment {
  id: string
  orderId: string
  orderCode: string
  customerName: string
  amount: number
  status: PaymentStatus
  gatewayId: string | null
  createdAt: string
  expiresAt: string
}

export interface OrderSummary {
  id: string
  code: string
  status: OrderStatus
  total: number
  itemsCount: number
  paymentStatus: PaymentStatus | null
  createdAt: string
}

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalItems: number
  totalPages: number
}

export interface AppConfig {
  simulationEnabled: boolean
  gatewayName: string
  gatewayEnvironment: string
  pixExpirationMinutes: number
}

export interface CreateOrderInput {
  items: { productId: number; quantity: number }[]
  customerName: string
  customerPhone: string
  deliveryType: DeliveryType
  address?: string
  notes?: string
}

export interface RegisterInput {
  name: string
  email: string
  password: string
}

export interface LoginInput {
  email: string
  password: string
}
