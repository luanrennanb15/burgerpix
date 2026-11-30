import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, normalizeFieldName, request } from './client'

describe('normalizeFieldName', () => {
  it.each([
    ['CustomerPhone', 'customerPhone'],
    ['customerPhone', 'customerPhone'],
    ['$.deliveryType', 'deliveryType'],
    ['Items[0].Quantity', 'items'],
    ['items', 'items'],
  ])('%s -> %s', (input, expected) => {
    expect(normalizeFieldName(input)).toBe(expected)
  })
})

describe('ApiError.fromProblem', () => {
  it('reads validation problem details', () => {
    const error = ApiError.fromProblem(400, {
      title: 'Dados inválidos',
      detail: 'Corrija os campos destacados e tente novamente.',
      errors: { Address: ['Informe o endereço para entrega.'] },
    })

    expect(error.status).toBe(400)
    expect(error.message).toBe('Corrija os campos destacados e tente novamente.')
    expect(error.fieldErrors).toEqual({ address: 'Informe o endereço para entrega.' })
  })

  it('falls back to a friendly message', () => {
    expect(ApiError.fromProblem(429, null).message).toMatch(/Aguarde um minuto/)
    expect(ApiError.fromProblem(502, null).message).toMatch(/Erro inesperado/)
  })
})

describe('request', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('turns a network failure into ApiError with status 0', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))

    await expect(request('/api/products')).rejects.toMatchObject({ status: 0 })
  })

  it('turns problem+json into ApiError', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(
        new Response(JSON.stringify({ title: 'Operação não permitida', detail: 'Este pedido não pode mais ser cancelado.' }), {
          status: 409,
          headers: { 'Content-Type': 'application/problem+json' },
        }),
      ),
    )

    await expect(request('/api/orders/1/cancel', { method: 'POST' })).rejects.toMatchObject({
      status: 409,
      message: 'Este pedido não pode mais ser cancelado.',
    })
  })
})
