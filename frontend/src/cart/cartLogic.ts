// Regras do carrinho como funções puras (fáceis de testar). O servidor recalcula tudo na hora do pedido;
// aqui é só a prévia que o cliente vê enquanto monta a comanda.

export const MAX_QUANTITY_PER_ITEM = 20
export const DELIVERY_FEE = 7.9
export const FREE_DELIVERY_FROM = 80

export interface CartItem {
  productId: number
  name: string
  price: number
  quantity: number
}

export type CartAction =
  | { type: 'add'; product: { id: number; name: string; price: number } }
  | { type: 'setQuantity'; productId: number; quantity: number }
  | { type: 'clear' }

export function cartReducer(items: CartItem[], action: CartAction): CartItem[] {
  switch (action.type) {
    case 'add': {
      const existing = items.find((i) => i.productId === action.product.id)
      if (existing) {
        return setQuantity(items, existing.productId, existing.quantity + 1)
      }
      return [...items, { productId: action.product.id, name: action.product.name, price: action.product.price, quantity: 1 }]
    }
    case 'setQuantity':
      return setQuantity(items, action.productId, action.quantity)
    case 'clear':
      return []
  }
}

function setQuantity(items: CartItem[], productId: number, quantity: number): CartItem[] {
  if (quantity <= 0) {
    return items.filter((i) => i.productId !== productId)
  }
  const capped = Math.min(quantity, MAX_QUANTITY_PER_ITEM)
  return items.map((i) => (i.productId === productId ? { ...i, quantity: capped } : i))
}

export function cartCount(items: CartItem[]): number {
  return items.reduce((sum, i) => sum + i.quantity, 0)
}

/** Soma em centavos para não acumular erro de ponto flutuante (0,1 + 0,2...). */
export function cartSubtotal(items: CartItem[]): number {
  const cents = items.reduce((sum, i) => sum + Math.round(i.price * 100) * i.quantity, 0)
  return cents / 100
}

export function estimateDeliveryFee(deliveryType: 'pickup' | 'delivery', subtotal: number): number {
  return deliveryType === 'delivery' && subtotal < FREE_DELIVERY_FROM ? DELIVERY_FEE : 0
}

/** Lê o carrinho salvo, descartando qualquer coisa malformada. */
export function parseStoredCart(raw: string | null): CartItem[] {
  if (!raw) return []
  try {
    const value: unknown = JSON.parse(raw)
    if (!Array.isArray(value)) return []
    return value.filter(
      (i): i is CartItem =>
        typeof i === 'object' &&
        i !== null &&
        Number.isInteger(i.productId) &&
        typeof i.name === 'string' &&
        typeof i.price === 'number' &&
        Number.isInteger(i.quantity) &&
        i.quantity > 0,
    )
  } catch {
    return []
  }
}
