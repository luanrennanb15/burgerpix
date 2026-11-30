import { MAX_QUANTITY_PER_ITEM } from '../cart/cartLogic'
import styles from './QuantityStepper.module.css'

interface Props {
  productName: string
  quantity: number
  onChange: (quantity: number) => void
}

export function QuantityStepper({ productName, quantity, onChange }: Props) {
  return (
    <div className={styles.stepper} role="group" aria-label={`Quantidade de ${productName}`}>
      <button
        type="button"
        className={styles.button}
        onClick={() => onChange(quantity - 1)}
        aria-label={quantity === 1 ? `Tirar ${productName} da comanda` : `Diminuir ${productName}`}
      >
        −
      </button>
      <span className={styles.value} aria-live="polite">
        {quantity}
      </span>
      <button
        type="button"
        className={styles.button}
        onClick={() => onChange(quantity + 1)}
        disabled={quantity >= MAX_QUANTITY_PER_ITEM}
        aria-label={`Aumentar ${productName}`}
      >
        +
      </button>
    </div>
  )
}
