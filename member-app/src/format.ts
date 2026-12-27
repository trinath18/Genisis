/** Money, dates and names as the member sees them. */
let currency = 'MYR'
export const setCurrency = (code: string) => {
  currency = code
}

export const money = (value: number | null | undefined, decimals?: number) =>
  value == null
    ? '—'
    : new Intl.NumberFormat('en-MY', {
        style: 'currency',
        currency,
        minimumFractionDigits: decimals ?? (Number.isInteger(value) ? 0 : 2),
        maximumFractionDigits: 2,
      }).format(value)

/** The calendar day of an ISO text, in no time zone: "2026-04-01T00:00:00" is 1 April everywhere. */
export const parseDay = (iso: string) => {
  const [year, month, day] = iso.slice(0, 10).split('-').map(Number)
  return new Date(year!, month! - 1, day!)
}

export const day = (iso: string | null | undefined) => (iso ? parseDay(iso).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' }) : '—')

export const toIso = (date: Date) => `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`

export const addDays = (iso: string, days: number) => {
  const date = parseDay(iso)
  date.setDate(date.getDate() + days)
  return toIso(date)
}

export const age = (born: string, today: string) => {
  const b = parseDay(born)
  const t = parseDay(today)
  const years = t.getFullYear() - b.getFullYear()
  return t < new Date(t.getFullYear(), b.getMonth(), b.getDate()) ? years - 1 : years
}

export const nights = (count: number) => `${count} ${count === 1 ? 'night' : 'nights'}`

export const initials = (name: string | null) =>
  (name ?? '')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0]!.toUpperCase())
    .join('')

/** First name for a greeting. HIS keeps names in capitals; elsewhere they are shown as recorded. */
export const firstName = (name: string | null) => {
  const word = (name ?? '').trim().split(/\s+/)[0] ?? ''
  return word.charAt(0).toUpperCase() + word.slice(1).toLowerCase()
}

export const fileSize = (bytes: number) => (bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`)
