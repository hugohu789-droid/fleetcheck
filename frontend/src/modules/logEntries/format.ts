/** An amount in its own currency ("$90.50", "A$12.00"). The contract types decimals as number or string. */
export function formatMoney(amount: number | string, currency: string): string {
  return new Intl.NumberFormat('en-NZ', { style: 'currency', currency }).format(Number(amount))
}

/** A whole number, grouped ("119,500"). */
export function formatNumber(value: number | string): string {
  return new Intl.NumberFormat('en-NZ', { maximumFractionDigits: 3 }).format(Number(value))
}
