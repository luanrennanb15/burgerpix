import { useEffect, useMemo, useReducer, type ReactNode } from 'react'
import { cartCount, cartReducer, cartSubtotal, parseStoredCart } from './cartLogic'
import { CartContext, type CartContextValue } from './useCart'

const STORAGE_KEY = 'burgerpix.cart'

export function CartProvider({ children }: { children: ReactNode }) {
  const [items, dispatch] = useReducer(cartReducer, null, () => parseStoredCart(localStorage.getItem(STORAGE_KEY)))

  // O carrinho sobrevive a um recarregamento da página.
  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(items))
  }, [items])

  const value = useMemo<CartContextValue>(
    () => ({
      items,
      count: cartCount(items),
      subtotal: cartSubtotal(items),
      quantityOf: (productId) => items.find((i) => i.productId === productId)?.quantity ?? 0,
      add: (product) => dispatch({ type: 'add', product }),
      setQuantity: (productId, quantity) => dispatch({ type: 'setQuantity', productId, quantity }),
      clear: () => dispatch({ type: 'clear' }),
    }),
    [items],
  )

  return <CartContext.Provider value={value}>{children}</CartContext.Provider>
}
