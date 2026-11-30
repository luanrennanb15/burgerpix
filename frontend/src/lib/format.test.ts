import { describe, expect, it } from 'vitest'
import { formatBRL, formatCountdown, maskPhone } from './format'

describe('format', () => {
  it('formats money in BRL', () => {
    expect(formatBRL(74.6)).toBe('R$ 74,60')
    expect(formatBRL(1234.5)).toBe('R$ 1.234,50')
  })

  it('masks phone numbers while typing', () => {
    expect(maskPhone('15')).toBe('(15')
    expect(maskPhone('1599999')).toBe('(15) 9999-9')
    expect(maskPhone('1532221234')).toBe('(15) 3222-1234')
    expect(maskPhone('15999990000')).toBe('(15) 99999-0000')
    expect(maskPhone('15 99999-0000 extra 123')).toBe('(15) 99999-0000')
  })

  it('formats countdown', () => {
    expect(formatCountdown(905)).toBe('15:05')
    expect(formatCountdown(-3)).toBe('00:00')
  })
})
