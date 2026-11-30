import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { api } from '../api/endpoints'
import type { Product } from '../api/types'
import { FREE_DELIVERY_FROM } from '../cart/cartLogic'
import { useCart } from '../cart/useCart'
import { CartTicket } from '../components/CartTicket'
import { ErrorState } from '../components/common'
import { QuantityStepper } from '../components/QuantityStepper'
import { formatBRL } from '../lib/format'
import { categoryLabel, categoryOrder } from '../lib/status'
import styles from './MenuPage.module.css'

export function MenuPage() {
  const products = useQuery({ queryKey: ['products'], queryFn: api.products, staleTime: 5 * 60_000 })
  const { count, subtotal } = useCart()

  return (
    <div className="page">
      <div className={styles.layout}>
        <div>
          <section className={styles.hero}>
            <h1>Smash na chapa, pagamento no Pix.</h1>
            <p>
              Monte sua comanda, pague com Pix e acompanhe o pedido por aqui. Entrega grátis a partir de{' '}
              {formatBRL(FREE_DELIVERY_FROM)}.
            </p>
          </section>

          {products.isPending && <MenuSkeleton />}
          {products.isError && <ErrorState error={products.error} onRetry={() => products.refetch()} />}
          {products.data &&
            categoryOrder.map((category) => {
              const items = products.data.filter((p) => p.category === category)
              if (items.length === 0) return null
              return (
                <section key={category} className={styles.category} aria-labelledby={`cat-${category}`}>
                  <h2 id={`cat-${category}`}>{categoryLabel[category]}</h2>
                  <ul className={styles.items}>
                    {items.map((product) => (
                      <MenuItem key={product.id} product={product} />
                    ))}
                  </ul>
                </section>
              )
            })}
        </div>

        <aside className={styles.aside} aria-label="Comanda">
          <CartTicket
            footer={
              count > 0 ? (
                <Link to="/checkout" className="btn btn--block">
                  Fechar pedido
                </Link>
              ) : (
                <button type="button" className="btn btn--block" disabled>
                  Fechar pedido
                </button>
              )
            }
          />
        </aside>
      </div>

      {count > 0 && (
        <Link to="/checkout" className={styles.mobileBar}>
          <span>
            Fechar pedido ({count} {count === 1 ? 'item' : 'itens'})
          </span>
          <span>{formatBRL(subtotal)}</span>
        </Link>
      )}
    </div>
  )
}

function MenuItem({ product }: { product: Product }) {
  const { quantityOf, add, setQuantity } = useCart()
  const quantity = quantityOf(product.id)

  return (
    <li className={styles.item}>
      <div className={styles.nameRow}>
        <h3 className={styles.name}>{product.name}</h3>
        <span className={styles.leader} aria-hidden="true" />
        <span className={styles.price}>{formatBRL(product.price)}</span>
      </div>
      <p className={styles.description}>
        {product.tag && <span className={styles.tag}>{product.tag}</span>}
        {product.description}
      </p>
      <div className={styles.action}>
        {quantity === 0 ? (
          <button
            type="button"
            className="btn btn--ghost"
            onClick={() => add(product)}
            aria-label={`Adicionar ${product.name} à comanda`}
          >
            Adicionar
          </button>
        ) : (
          <QuantityStepper
            productName={product.name}
            quantity={quantity}
            onChange={(q) => setQuantity(product.id, q)}
          />
        )}
      </div>
    </li>
  )
}

function MenuSkeleton() {
  return (
    <div aria-label="Carregando cardápio" role="status">
      {Array.from({ length: 5 }, (_, i) => (
        <div key={i} className={styles.skeleton} />
      ))}
    </div>
  )
}
