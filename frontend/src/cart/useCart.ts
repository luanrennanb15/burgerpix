import { createContext, useContext } from 'react'
import type { Product } from '../api/types'
import type { CartItem } from './cartLogic'

export interface CartContextValue {
  items: CartItem[]
  count: number
  subtotal: number
  quantityOf: (productId: number) => number
  add: (product: Pick<Product, 'id' | 'name' | 'price'>) => void
  setQuantity: (productId: number, quantity: number) => void
  clear: () => void
}

export const CartContext = createContext<CartContextValue | null>(null)

export function useCart(): CartContextValue {
  const context = useContext(CartContext)
  if (!context) throw new Error('useCart precisa estar dentro de <CartProvider>')
  return context
}
