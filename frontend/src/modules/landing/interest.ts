/** What a visitor says about their fleet. Kept in the page only: never stored, sent or put in the address. */
export interface Interest {
  organisation: string
  email: string
  vehicles: string | null
  method: string | null
}

export const vehicleRanges = ['1-4', '5-10', '11-20', '21-30', '31+'] as const
export const currentMethods = ['spreadsheet', 'paper', 'calendar', 'software', 'none'] as const

/** The text a visitor sends or copies: what they entered, in the words `t` gives. */
export function interestDraft(
  t: (key: string, values?: Record<string, unknown>) => string,
  interest: Interest,
): string {
  const line = (label: string, value: string) => `${t(`landing.interest.${label}`)}: ${value}`
  return [
    t('landing.interest.draftSubject', { name: t('app.name') }),
    '',
    line('organisation', interest.organisation.trim()),
    line('email', interest.email.trim()),
    line('vehicles', t(`landing.interest.ranges.${interest.vehicles}`)),
    ...(interest.method ? [line('method', t(`landing.interest.methods.${interest.method}`))] : []),
  ].join('\n')
}
