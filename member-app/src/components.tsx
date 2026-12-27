import { useEffect, useId, useRef, type ReactNode } from 'react'
import { useNavigate } from 'react-router-dom'
import { day, money } from './format'
import { claimStatuses, claimTypes, limitUsed, type Tone } from './rules'
import type { Claim, Person, PortalConfig } from './types'

export const BrandMark = () => (
  <svg width="30" height="30" viewBox="0 0 30 30" aria-hidden="true">
    <rect width="30" height="30" rx="9" fill="#b8f5d0" />
    <path d="M8 21V9l7 7 7-7v12" fill="none" stroke="#0b0b0b" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
  </svg>
)

export const Pill = ({ of: [label, tone] }: { of: [string, Tone] }) => <span className={`pill s-${tone}`}>{label}</span>

/** Sets the page's title. */
export function useTitle(title: string, brand: string) {
  useEffect(() => {
    document.title = `${title} · ${brand}`
  }, [title, brand])
}

export const Bar = ({ value, label }: { value: number; label: string }) => {
  const percent = Math.round(Math.min(1, Math.max(0, value)) * 100)
  return (
    <div className="bar" role="progressbar" aria-label={label} aria-valuenow={percent} aria-valuemin={0} aria-valuemax={100}>
      <i style={{ width: `${percent}%` }} />
    </div>
  )
}

export function LimitBar({ person, label }: { person: Person; label: string }) {
  const used = limitUsed(person)
  return (
    <div className="limit">
      <div className="row between small">
        <b>{label}</b>
        <span className="muted">{used == null ? 'No annual limit' : `${money(used)} of ${money(person.annualLimit)}`}</span>
      </div>
      {used != null && <Bar value={person.annualLimit ? used / person.annualLimit : 0} label={`${label}: limit used`} />}
      {used != null && person.sharesLimit && <span className="hint">Shared with others on this policy</span>}
    </div>
  )
}

/** A label with its field, hint and error, tied together for screen readers. */
export function Field({ label, hint, error, wide, children }: { label: string; hint?: ReactNode; error?: string; wide?: boolean; children: (props: { id: string; 'aria-describedby'?: string; 'aria-invalid'?: boolean }) => ReactNode }) {
  const id = useId()
  const about = [error && `${id}e`, hint && `${id}h`].filter(Boolean).join(' ')
  return (
    <div className={wide ? 'field wide' : 'field'}>
      <label htmlFor={id}>{label}</label>
      {children({ id, 'aria-describedby': about || undefined, 'aria-invalid': error ? true : undefined })}
      {error && (
        <div className="err" id={`${id}e`}>
          {error}
        </div>
      )}
      {hint && (
        <div className="hint" id={`${id}h`}>
          {hint}
        </div>
      )}
    </div>
  )
}

export const Facts = ({ rows }: { rows: [label: string, value: ReactNode][] }) => (
  <dl className="facts">
    {rows
      .filter(([, value]) => value != null && value !== '')
      .map(([label, value]) => (
        <div key={label}>
          <dt>{label}</dt>
          <dd>{value}</dd>
        </div>
      ))}
  </dl>
)

export const Loading = ({ what }: { what: string }) => (
  <p className="muted" role="status">
    Loading {what}…
  </p>
)

export const LoadError = ({ message, retry }: { message: string; retry: () => void }) => (
  <div className="card notice" role="alert">
    <p>{message}</p>
    <button className="btn sm" onClick={retry}>
      Try again
    </button>
  </div>
)

export function Support({ config }: { config: PortalConfig }) {
  if (!config.supportEmail && !config.supportPhone) return null
  return (
    <>
      {config.supportPhone && <a href={`tel:${config.supportPhone.replace(/[^+\d]/g, '')}`}>{config.supportPhone}</a>}
      {config.supportPhone && config.supportEmail && ' or '}
      {config.supportEmail && <a href={`mailto:${config.supportEmail}`}>{config.supportEmail}</a>}
    </>
  )
}

/** A dialog that is open for as long as it is on the page. The browser keeps the focus in it and closes it on Escape. */
export function Panel({ label, centre, onClose, children }: { label: string; centre?: boolean; onClose: () => void; children: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const dialog = ref.current
    const before = document.activeElement
    if (!dialog?.open) dialog?.showModal()
    return () => {
      dialog?.close()
      if (before instanceof HTMLElement && before.isConnected) before.focus()
    }
  }, [])
  return (
    <dialog
      ref={ref}
      className={centre ? 'panel centre' : 'panel'}
      aria-label={label}
      onCancel={(event) => {
        event.preventDefault()
        onClose()
      }}
      onClick={(event) => {
        if (event.target === event.currentTarget) onClose()
      }}
    >
      <div className="inside">
        <button className="x noprint" onClick={onClose} aria-label="Close">
          ×
        </button>
        {children}
      </div>
    </dialog>
  )
}

export function ClaimTable({ claims }: { claims: Claim[] }) {
  const navigate = useNavigate()
  if (!claims.length) return <p className="muted">No claims to show.</p>
  return (
    <table className="stack">
      <thead>
        <tr>
          <th>Claim</th>
          <th>Patient</th>
          <th>Service</th>
          <th className="num">Billed</th>
          <th className="num">Approved</th>
          <th>Status</th>
        </tr>
      </thead>
      <tbody>
        {claims.map((claim) => (
          <tr key={claim.claimNo} className="click" onClick={() => navigate(`/claims/${encodeURIComponent(claim.claimNo)}`)}>
            <td data-l="Claim">
              <button className="rowlink">{claim.claimNo}</button>
              <br />
              <span className="muted small">{day(claim.serviceDate)}</span>
            </td>
            <td data-l="Patient">{claim.patient}</td>
            <td data-l="Service">
              {claimTypes[claim.type]}
              <br />
              <span className="muted small">{claim.hospital}</span>
            </td>
            <td data-l="Billed" className="num">
              {money(claim.billed)}
            </td>
            <td data-l="Approved" className="num">
              {money(claim.approved)}
            </td>
            <td data-l="Status">
              <Pill of={claimStatuses[claim.status]} />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
