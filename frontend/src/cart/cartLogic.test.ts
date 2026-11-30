import { describe, expect, it } from 'vitest'
import {
  cartCount,
  cartReducer,
  cartSubtotal,
  estimateDeliveryFee,
  MAX_QUANTITY_PER_ITEM,
  parseStoredCart,
  type CartItem,
} from './cartLogic'

const smash = { id: 1, name: 'Smash Clássico', price: 29.9 }
const refri = { id: 7, name: 'Refrigerante Lata', price: 6.9 }

describe('cartReducer', () => {
  it('adds a new product and increments an existing one', () => {
    let items: CartItem[] = []
    items = cartReducer(items, { type: 'add', product: smash })
    items = cartReducer(items, { type: 'add', product: smash })
    items = cartReducer(items, { type: 'add', product: refri })

    expect(items).toEqual([
      { productId: 1, name: 'Smash Clássico', price: 29.9, quantity: 2 },
      { productId: 7, name: 'Refrigerante Lata', price: 6.9, quantity: 1 },
    ])
  })

  it('removes the item when quantity drops to zero', () => {
    const items = cartReducer([{ productId: 1, name: 'x', price: 1, quantity: 1 }], {
      type: 'setQuantity',
      productId: 1,
      quantity: 0,
    })
    expect(items).toEqual([])
  })

  it('caps the quantity per item', () => {
    const items = cartReducer([{ productId: 1, name: 'x', price: 1, quantity: 1 }], {
      type: 'setQuantity',
      productId: 1,
      quantity: 99,
    })
    expect(items[0].quantity).toBe(MAX_QUANTITY_PER_ITEM)
  })
})

describe('totals', () => {
  it('sums in cents to avoid floating point errors', () => {
    const items: CartItem[] = [
      { productId: 1, name: 'a', price: 29.9, quantity: 3 },
      { productId: 2, name: 'b', price: 0.1, quantity: 2 },
    ]
    expect(cartSubtotal(items)).toBe(89.9)
    expect(cartCount(items)).toBe(5)
  })

  it('charges delivery below R$ 80 only', () => {
    expect(estimateDeliveryFee('delivery', 79.99)).toBe(7.9)
    expect(estimateDeliveryFee('delivery', 80)).toBe(0)
    expect(estimateDeliveryFee('pickup', 10)).toBe(0)
  })
})

describe('parseStoredCart', () => {
  it('ignores invalid data', () => {
    expect(parseStoredCart('not json')).toEqual([])
    expect(parseStoredCart('{"a":1}')).toEqual([])
    expect(parseStoredCart('[{"productId":1,"name":"ok","price":5,"quantity":2},{"productId":"x"}]')).toEqual([
      { productId: 1, name: 'ok', price: 5, quantity: 2 },
    ])
  })
})
