import { describe, expect, it } from 'vitest'

import { today } from '@/shared/utils/dates'

import { formatMoney } from '../format'
import { blankForm, checkForm, fieldsOf, formOf, toFields, type EntryForm } from '../forms'

import { logEntry } from './logEntryTestApi'

const form = (overrides: Partial<EntryForm>): EntryForm => ({ ...blankForm(), ...overrides })
const wrong = (overrides: Partial<EntryForm>) => Object.keys(checkForm(form(overrides))).sort()

// specs/maintenance-and-usage.md, "Vehicle log", task 2, criterion 1: the same rules as the API's LogEntryDetails.
describe('the fields of an entry', () => {
  it('asks for the type first, then for what the type needs', () => {
    expect(fieldsOf(null)).toEqual([])
    expect(wrong({})).toEqual(['type'])
    expect(wrong({ type: 'fuel' })).toEqual(['amount', 'litres'])
    expect(wrong({ type: 'charging' })).toEqual(['amount', 'kwh'])
    expect(wrong({ type: 'service' })).toEqual(['description'])
    expect(wrong({ type: 'tolls' })).toEqual(['amount'])
    expect(wrong({ type: 'other' })).toEqual(['title'])
    expect(wrong({ type: 'tolls', amount: 2.4 })).toEqual([])
  })

  it('takes 0 for charging, warranty work and a note, and not for a toll', () => {
    expect(wrong({ type: 'charging', amount: 0, kwh: 30 })).toEqual([])
    expect(wrong({ type: 'repair', amount: 0, description: 'Warranty' })).toEqual([])
    expect(wrong({ type: 'tolls', amount: 0 })).toEqual(['amount'])
  })

  it.each([
    [{ amount: 10.005 }, ['amount']],
    [{ amount: 10_000_000 }, ['amount']],
    [{ amount: 1.15, gstAmount: 0.15 }, []],
    [{ amount: 10, gstAmount: 10.01 }, ['gstAmount']],
    [{ amount: 10, supplier: 'x'.repeat(101) }, ['supplier']],
    [{ amount: 10, notes: 'x'.repeat(1001) }, ['notes']],
    [{ amount: 10, odometerKm: 1.5 }, ['odometerKm']],
    [{ amount: 10, odometerKm: 2_000_001 }, ['odometerKm']],
    [{ amount: 10, date: null }, ['date']],
    [{ amount: 10, date: '2999-01-01' }, ['date']],
  ])('checks %o', (values, fields) => {
    expect(wrong({ type: 'parking', ...values })).toEqual(fields)
  })

  it('wants the next service after this one, each limit on its own', () => {
    const service = { type: 'service', description: 'Oil', date: '2026-12-01', odometerKm: 100 }
    expect(wrong({ ...service, nextServiceDate: '2026-12-01', nextServiceKm: 100 })).toEqual([
      'nextServiceDate',
      'nextServiceKm',
    ])
    expect(wrong({ ...service, nextServiceDate: '2026-12-02', nextServiceKm: 101 })).toEqual([])
  })

  it('sends the fields of the type only, and a blank text as none', () => {
    const typed = form({ type: 'tolls', amount: 5, litres: 40, title: 'Mats', supplier: '  ' })

    expect(toFields(typed)).toEqual({
      date: today(),
      amount: 5,
      gstAmount: null,
      supplier: null,
      odometerKm: null,
      paymentMethod: 'company',
      notes: null,
    })
  })

  it('reads an entry into the form and back', () => {
    const entry = logEntry()
    const fields = toFields(formOf(entry))

    expect(entry).toMatchObject(fields)
    expect(Object.keys(fields)).toContain('litres')
  })

  it('shows an amount in its own currency', () => {
    expect(formatMoney(90.5, 'NZD')).toBe('$90.50')
    expect(formatMoney('1200', 'AUD')).toBe('A$1,200.00')
  })
})
