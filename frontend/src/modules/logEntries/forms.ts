import { today } from '@/shared/utils/dates'

import { limits, maintenanceTypes, type LogEntry } from './types'

/** The form's values, whatever the type: changing the type keeps what was typed. */
export interface EntryForm {
  type: string | null
  date: string | null
  amount: number | null
  gstAmount: number | null
  supplier: string
  odometerKm: number | null
  paymentMethod: string
  notes: string
  litres: number | null
  isFullTank: boolean
  kwh: number | null
  chargingPlace: string | null
  description: string
  nextServiceDate: string | null
  nextServiceKm: number | null
  title: string
}
export type Field = keyof EntryForm
/** A text of `locales/en.ts` and what it names. */
export interface Message {
  key: string
  values?: Record<string, unknown>
}

const common: Field[] = [
  'date',
  'amount',
  'gstAmount',
  'supplier',
  'odometerKm',
  'paymentMethod',
  'notes',
]
const own: Record<string, Field[]> = {
  fuel: ['litres', 'isFullTank'],
  charging: ['kwh', 'chargingPlace'],
  service: ['description', 'nextServiceDate', 'nextServiceKm'],
  repair: ['description'],
  tyres: ['description'],
  other: ['title'],
}

/** The fields an entry of the type has (Domain, `LogEntryDetails.Check`); no others are shown or sent. */
export const fieldsOf = (type: string | null): Field[] =>
  type === null ? [] : [...(own[type] ?? []), ...common]

export const isMaintenance = (type: string | null) =>
  (maintenanceTypes as readonly (string | null)[]).includes(type)

export const blankForm = (): EntryForm => ({
  type: null,
  date: today(),
  amount: null,
  gstAmount: null,
  supplier: '',
  odometerKm: null,
  paymentMethod: 'company',
  notes: '',
  litres: null,
  isFullTank: true,
  kwh: null,
  chargingPlace: null,
  description: '',
  nextServiceDate: null,
  nextServiceKm: null,
  title: '',
})

// The contract types numbers as number or string (.NET's number handling); the API sends numbers.
const number = (value: number | string | null) => (value === null ? null : Number(value))

export const formOf = (entry: LogEntry): EntryForm => ({
  type: entry.type,
  date: entry.date,
  amount: number(entry.amount),
  gstAmount: number(entry.gstAmount),
  supplier: entry.supplier ?? '',
  odometerKm: number(entry.odometerKm),
  paymentMethod: entry.paymentMethod,
  notes: entry.notes ?? '',
  litres: number(entry.litres),
  isFullTank: entry.isFullTank ?? false,
  kwh: number(entry.kwh),
  chargingPlace: entry.chargingPlace,
  description: entry.description ?? '',
  nextServiceDate: entry.nextServiceDate,
  nextServiceKm: number(entry.nextServiceKm),
  title: entry.title ?? '',
})

/** The fields of the type as the API takes them: a blank text is none. */
export function toFields(form: EntryForm) {
  return Object.fromEntries(
    fieldsOf(form.type).map((field) => {
      const value = form[field]
      return [field, typeof value === 'string' ? value.trim() || null : value]
    }),
  ) as Partial<EntryForm> & { date: string }
}

const required: Message = { key: 'logEntries.invalid.required' }
const hasDecimals = (value: number, atMost: number) => Number(value.toFixed(atMost)) === value

/** What is wrong with an amount, or null. `min` is 0.01 where the type must have cost something. */
export function amountError(amount: number | null, needed: boolean, min = 0.01): Message | null {
  if (amount === null) return needed ? required : null
  if (amount < min || amount > limits.amount || !hasDecimals(amount, 2))
    return { key: min > 0 ? 'logEntries.invalid.amount' : 'logEntries.invalid.amountOrZero' }
  return null
}

export function gstError(gst: number | null, amount: number | null): Message | null {
  if (gst === null) return null
  if (amount === null) return { key: 'logEntries.invalid.gstAlone' }
  return gst < 0 || gst > amount || !hasDecimals(gst, 2) ? { key: 'logEntries.invalid.gst' } : null
}

function quantityError(value: number | null): Message | null {
  if (value === null) return required
  return value <= 0 || value > limits.quantity || !hasDecimals(value, 3)
    ? { key: 'logEntries.invalid.quantity' }
    : null
}

function readingError(value: number | null): Message | null {
  return value !== null && (!Number.isInteger(value) || value < 0 || value > limits.readingKm)
    ? { key: 'logEntries.invalid.reading' }
    : null
}

const textError = (value: string, max: number, needed = false): Message | null => {
  const length = value.trim().length
  if (length === 0) return needed ? required : null
  return length > max ? { key: 'logEntries.invalid.tooLong', values: { max } } : null
}

/** The same checks as the API's, for speed: the first problem of each field (docs/frontend.md, Forms). */
export function checkForm(form: EntryForm): Partial<Record<Field, Message>> {
  if (form.type === null) return { type: required }
  const optionalAmount = isMaintenance(form.type) || form.type === 'other'
  const { date, nextServiceDate, nextServiceKm, odometerKm } = form
  const checks: Partial<Record<Field, Message | null>> = {
    // Dates are YYYY-MM-DD strings, which compare correctly as text (docs/frontend.md, Dates).
    date: date === null ? required : date > today() ? { key: 'logEntries.invalid.future' } : null,
    amount: amountError(
      form.amount,
      !optionalAmount,
      optionalAmount || form.type === 'charging' ? 0 : 0.01,
    ),
    gstAmount: gstError(form.gstAmount, form.amount),
    supplier: textError(form.supplier, limits.supplier),
    odometerKm: readingError(odometerKm),
    notes: textError(form.notes, limits.notes),
    litres: quantityError(form.litres),
    kwh: quantityError(form.kwh),
    description: textError(form.description, limits.description, true),
    nextServiceDate:
      nextServiceDate !== null && date !== null && nextServiceDate <= date
        ? { key: 'logEntries.invalid.nextServiceLater' }
        : null,
    nextServiceKm:
      readingError(nextServiceKm) ??
      (nextServiceKm !== null && odometerKm !== null && nextServiceKm <= odometerKm
        ? { key: 'logEntries.invalid.nextServiceLater' }
        : null),
    title: textError(form.title, limits.title, true),
  }
  return Object.fromEntries(
    fieldsOf(form.type).flatMap((field) => (checks[field] ? [[field, checks[field]]] : [])),
  )
}
