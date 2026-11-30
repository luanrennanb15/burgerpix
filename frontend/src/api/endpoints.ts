import { request } from './client'
import type {
  AppConfig,
  AuthResponse,
  CreateOrderInput,
  LoginInput,
  Order,
  OrderSummary,
  Paged,
  Payment,
  Product,
  RegisterInput,
  SimulationAction,
  User,
} from './types'

const id = (value: string) => encodeURIComponent(value)

export const api = {
  config: () => request<AppConfig>('/api/config'),
  products: () => request<Product[]>('/api/products'),

  register: (input: RegisterInput) => request<AuthResponse>('/api/auth/register', { method: 'POST', body: input }),
  login: (input: LoginInput) => request<AuthResponse>('/api/auth/login', { method: 'POST', body: input }),
  me: () => request<User>('/api/auth/me'),

  createOrder: (input: CreateOrderInput) => request<Order>('/api/orders', { method: 'POST', body: input }),
  listOrders: (page: number) => request<Paged<OrderSummary>>(`/api/orders?page=${page}&pageSize=10`),
  getOrder: (orderId: string) => request<Order>(`/api/orders/${id(orderId)}`),
  retryPayment: (orderId: string) => request<Order>(`/api/orders/${id(orderId)}/payments`, { method: 'POST' }),
  cancelOrder: (orderId: string) => request<Order>(`/api/orders/${id(orderId)}/cancel`, { method: 'POST' }),

  syncPayment: (paymentId: string) => request<Payment>(`/api/payments/${id(paymentId)}?sync=true`),
  simulatePayment: (paymentId: string, action: SimulationAction) =>
    request<Payment>(`/api/payments/${id(paymentId)}/simulate`, { method: 'POST', body: { action } }),
}
