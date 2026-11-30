import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useNavigate } from 'react-router-dom'
import { toast } from 'sonner'
import { z } from 'zod'
import { ApiError } from '../api/client'
import { api } from '../api/endpoints'
import { useAuth } from '../auth/useAuth'
import { estimateDeliveryFee } from '../cart/cartLogic'
import { useCart } from '../cart/useCart'
import { CartTicket } from '../components/CartTicket'
import { EmptyState, Field } from '../components/common'
import { describedBy } from '../lib/forms'
import { formatBRL, maskPhone } from '../lib/format'
import styles from './CheckoutPage.module.css'

const schema = z
  .object({
    customerName: z.string().trim().min(2, 'Informe o nome de quem vai receber.').max(80, 'Use até 80 caracteres.'),
    customerPhone: z.string().refine((value) => {
      const digits = value.replace(/\D/g, '').length
      return digits === 10 || digits === 11
    }, 'Informe o telefone com DDD, por exemplo (15) 99999-0000.'),
    deliveryType: z.enum(['pickup', 'delivery']),
    address: z.string().trim().max(200, 'Use até 200 caracteres.'),
    notes: z.string().trim().max(300, 'Use até 300 caracteres.'),
  })
  .superRefine((value, ctx) => {
    if (value.deliveryType === 'delivery' && value.address.length === 0) {
      ctx.addIssue({ code: 'custom', path: ['address'], message: 'Informe o endereço para entrega.' })
    }
  })

type CheckoutForm = z.infer<typeof schema>
const FORM_FIELDS: (keyof CheckoutForm)[] = ['customerName', 'customerPhone', 'deliveryType', 'address', 'notes']

export function CheckoutPage() {
  const { user } = useAuth()
  const cart = useCart()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    control,
    formState: { errors },
  } = useForm<CheckoutForm>({
    resolver: zodResolver(schema),
    defaultValues: { customerName: user?.name ?? '', customerPhone: '', deliveryType: 'delivery', address: '', notes: '' },
  })

  const deliveryType = useWatch({ control, name: 'deliveryType' })
  const total = cart.subtotal + estimateDeliveryFee(deliveryType, cart.subtotal)

  const createOrder = useMutation({
    mutationFn: api.createOrder,
    onSuccess: (order) => {
      cart.clear()
      queryClient.setQueryData(['order', order.id], order)
      queryClient.invalidateQueries({ queryKey: ['orders'] })

      if (order.currentPayment?.status === 'failed') {
        toast.error(`Pedido ${order.code} criado, mas o Pix não foi gerado. Tente gerar de novo.`)
      } else {
        toast.success(`Pedido ${order.code} criado. Agora é só pagar o Pix.`)
      }
      navigate(`/pedidos/${order.id}`)
    },
    onError: (error) => {
      if (error instanceof ApiError) {
        let mappedToField = false
        for (const [field, message] of Object.entries(error.fieldErrors)) {
          if ((FORM_FIELDS as string[]).includes(field)) {
            setError(field as keyof CheckoutForm, { message })
            mappedToField = true
          }
        }
        if (mappedToField) return
      }
      setFormError(error instanceof Error ? error.message : 'Não foi possível criar o pedido.')
    },
  })

  if (cart.items.length === 0 && !createOrder.isPending) {
    return (
      <div className="page">
        <EmptyState title="Sua comanda está vazia">
          <p>Escolha pelo menos um item no cardápio para fechar o pedido.</p>
          <Link to="/" className="btn">
            Ver cardápio
          </Link>
        </EmptyState>
      </div>
    )
  }

  const onSubmit = handleSubmit((values) => {
    setFormError(null)
    createOrder.mutate({
      items: cart.items.map((i) => ({ productId: i.productId, quantity: i.quantity })),
      customerName: values.customerName,
      customerPhone: values.customerPhone,
      deliveryType: values.deliveryType,
      address: values.deliveryType === 'delivery' ? values.address : undefined,
      notes: values.notes || undefined,
    })
  })

  return (
    <div className="page">
      <h1 className={styles.title}>Fechar pedido</h1>
      <div className={styles.layout}>
        <form className={`paper ${styles.form}`} onSubmit={onSubmit} noValidate>
          <h2>Seus dados</h2>

          <Field id="customerName" label="Nome de quem vai receber" error={errors.customerName?.message}>
            <input
              id="customerName"
              autoComplete="name"
              aria-invalid={!!errors.customerName}
              aria-describedby={describedBy('customerName', errors.customerName?.message)}
              {...register('customerName')}
            />
          </Field>

          <Field
            id="customerPhone"
            label="Telefone"
            error={errors.customerPhone?.message}
            hint="Usamos só para avisar sobre o pedido."
          >
            <input
              id="customerPhone"
              type="tel"
              inputMode="tel"
              autoComplete="tel-national"
              placeholder="(15) 99999-0000"
              aria-invalid={!!errors.customerPhone}
              aria-describedby={describedBy('customerPhone', errors.customerPhone?.message, 'hint')}
              {...register('customerPhone', {
                onChange: (e) => setValue('customerPhone', maskPhone(e.target.value)),
              })}
            />
          </Field>

          <fieldset className={styles.choices}>
            <legend>Como você quer receber?</legend>
            <label className={styles.choice}>
              <input type="radio" value="delivery" {...register('deliveryType')} />
              <span className={styles.choiceTitle}>Entrega</span>
              <span className={styles.choiceHint}>{formatBRL(7.9)}, grátis acima de {formatBRL(80)}</span>
            </label>
            <label className={styles.choice}>
              <input type="radio" value="pickup" {...register('deliveryType')} />
              <span className={styles.choiceTitle}>Retirar no balcão</span>
              <span className={styles.choiceHint}>Sem taxa</span>
            </label>
          </fieldset>

          {deliveryType === 'delivery' && (
            <Field id="address" label="Endereço de entrega" error={errors.address?.message}>
              <input
                id="address"
                autoComplete="street-address"
                placeholder="Rua, número, bairro"
                aria-invalid={!!errors.address}
                aria-describedby={describedBy('address', errors.address?.message)}
                {...register('address')}
              />
            </Field>
          )}

          <Field id="notes" label="Observações (opcional)" error={errors.notes?.message}>
            <textarea
              id="notes"
              placeholder="Ex.: sem cebola, ponto da carne"
              aria-describedby={describedBy('notes', errors.notes?.message)}
              {...register('notes')}
            />
          </Field>

          {formError && (
            <p className="notice" role="alert">
              {formError}
            </p>
          )}

          <button type="submit" className="btn btn--large btn--block" disabled={createOrder.isPending}>
            {createOrder.isPending ? 'Gerando o Pix…' : `Gerar Pix de ${formatBRL(total)}`}
          </button>
        </form>

        <aside className={styles.aside} aria-label="Resumo do pedido">
          <CartTicket deliveryType={deliveryType} />
          <Link to="/" className={styles.editLink}>
            Alterar itens
          </Link>
        </aside>
      </div>
    </div>
  )
}
