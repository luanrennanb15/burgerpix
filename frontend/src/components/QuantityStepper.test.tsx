import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { QuantityStepper } from './QuantityStepper'

describe('QuantityStepper', () => {
  it('calls onChange with the new quantity', () => {
    const onChange = vi.fn()
    render(<QuantityStepper productName="Smash Clássico" quantity={2} onChange={onChange} />)

    fireEvent.click(screen.getByRole('button', { name: 'Aumentar Smash Clássico' }))
    fireEvent.click(screen.getByRole('button', { name: 'Diminuir Smash Clássico' }))

    expect(onChange).toHaveBeenNthCalledWith(1, 3)
    expect(onChange).toHaveBeenNthCalledWith(2, 1)
  })

  it('labels the minus button as removal when quantity is 1', () => {
    render(<QuantityStepper productName="Onion Rings" quantity={1} onChange={() => {}} />)

    expect(screen.getByRole('button', { name: 'Tirar Onion Rings da comanda' })).toBeInTheDocument()
  })
})
