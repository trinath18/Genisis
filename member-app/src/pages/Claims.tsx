import { useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { ClaimTable, Facts, Field, LoadError, Loading, Panel, Pill, Support, useTitle } from '../components'
import { useData } from '../data'
import { day, money } from '../format'
import { usePortal } from '../portal'
import { claimStatuses, claimTypes, filterClaims, noFilter, splitBill, type ClaimFilter } from '../rules'
import type { Claim, ClaimDetail } from '../types'

export function Claims() {
  const { config, me } = usePortal()
  useTitle('Claims', config.brandName)
  const { claimNo } = useParams()
  const [query] = useSearchParams()
  const navigate = useNavigate()
  const claims = useData<Claim[]>('claims')
  const [filter, setFilter] = useState<ClaimFilter>({ ...noFilter, person: query.get('person') ?? '' })
  const set = (change: Partial<ClaimFilter>) => setFilter((now) => ({ ...now, ...change }))

  const all = claims.data ?? []
  const list = filterClaims(all, filter)
  const total = (field: 'billed' | 'approved') => list.reduce((sum, claim) => sum + (claim[field] ?? 0), 0)
  const statuses = Object.entries(claimStatuses).filter(([status]) => all.some((claim) => claim.status === status))
  const types = Object.entries(claimTypes).filter(([type]) => all.some((claim) => claim.type === type))

  return (
    <section className="band">
      <div className="wrap">
        <h1>Claims</h1>
        {claims.error && <LoadError message={claims.error} retry={claims.reload} />}
        {!claims.data ? (
          !claims.error && <Loading what="your claims" />
        ) : (
          <>
            <div className="filters">
              <Field label="Patient">
                {(props) => (
                  <select {...props} value={filter.person} onChange={(event) => set({ person: event.target.value })}>
                    <option value="">Whole family</option>
                    {me.people.map((person) => (
                      <option key={person.coverId} value={person.coverId}>
                        {person.name}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
              <Field label="Status">
                {(props) => (
                  <select {...props} value={filter.status} onChange={(event) => set({ status: event.target.value })}>
                    <option value="">All statuses</option>
                    {statuses.map(([status, [label]]) => (
                      <option key={status} value={status}>
                        {label}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
              <Field label="Type">
                {(props) => (
                  <select {...props} value={filter.type} onChange={(event) => set({ type: event.target.value })}>
                    <option value="">All types</option>
                    {types.map(([type, label]) => (
                      <option key={type} value={type}>
                        {label}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
              <Field label="Search">{(props) => <input {...props} type="search" value={filter.text} onChange={(event) => set({ text: event.target.value })} placeholder="Claim number or hospital" />}</Field>
            </div>
            <div className="row between">
              <p className="tight" role="status">
                <b>{list.length}</b> {list.length === 1 ? 'claim' : 'claims'} · billed {money(total('billed'))} · approved {money(total('approved'))}
              </p>
              {Object.values(filter).some(Boolean) && (
                <button className="link" onClick={() => setFilter(noFilter)}>
                  Clear filters
                </button>
              )}
            </div>
            <ClaimTable claims={list} />
            <p className="hint">Hospital and related claims. Clinic visits under an outpatient plan aren’t shown here.</p>
          </>
        )}
      </div>
      {claimNo && <ClaimPanel key={claimNo} claimNo={claimNo} onClose={() => navigate('/claims')} />}
    </section>
  )
}

function ClaimPanel({ claimNo, onClose }: { claimNo: string; onClose: () => void }) {
  const { config } = usePortal()
  const { data, error, reload } = useData<ClaimDetail>(`claims/${encodeURIComponent(claimNo)}`)
  return (
    <Panel label={`Claim ${claimNo}`} onClose={onClose}>
      <p className="muted small tight">Claim</p>
      <h2>{claimNo}</h2>
      {error ? <LoadError message={error} retry={reload} /> : !data ? <Loading what="the claim" /> : <ClaimBody detail={data} help={<Support config={config} />} hasHelp={!!(config.supportEmail || config.supportPhone)} />}
    </Panel>
  )
}

function ClaimBody({ detail: { claim, items }, help, hasHelp }: { detail: ClaimDetail; help: React.ReactNode; hasHelp: boolean }) {
  const { billed, plan, coPay, notCovered } = splitBill(claim)
  const share = (value: number) => ({ width: `${billed ? (value / billed) * 100 : 0}%` })
  const refused = claim.status === 'Rejected' || claim.status === 'Cancelled'
  const steps: [label: string, date: string | null, done: boolean][] = [
    ['Received', claim.registered, true],
    ...(claim.status === 'InfoNeeded' ? [['Waiting for documents', null, false] as [string, null, boolean]] : []),
    ...(refused
      ? [[claimStatuses[claim.status][0], claim.rejectedOn, true] as [string, string | null, boolean]]
      : ([
          ['Assessed', claim.decidedOn, claim.billed != null],
          ...(claim.status === 'NotCovered' ? [] : [['Paid', claim.paidOn, claim.status === 'Paid']]),
        ] as [string, string | null, boolean][])),
  ]
  return (
    <>
      <div className="row">
        <Pill of={claimStatuses[claim.status]} />
        <span className="small muted">
          {claimTypes[claim.type]} · {day(claim.serviceDate)}
        </span>
      </div>
      {claim.note && <p className="card notice">{claim.note}</p>}
      {claim.status === 'InfoNeeded' && (
        <p className="card notice">
          We’re waiting for documents before we can assess this claim. The hospital usually sends them. {hasHelp && <>To check what is missing, contact us on {help}.</>}
        </p>
      )}
      <Facts
        rows={[
          ['Patient', claim.patient],
          ['Hospital', claim.hospital],
          ['Admitted', day(claim.serviceDate)],
          ['Discharged', claim.discharged && day(claim.discharged)],
          ['Paid how', claim.reimbursement ? 'You paid, and we pay you back' : 'We pay the hospital'],
          ['Guarantee letter', claim.letterNo && <Link to="/letters">{claim.letterNo}</Link>],
        ]}
      />
      <h3>Amounts</h3>
      {claim.billed == null ? (
        <p className="muted">{refused ? 'Nothing is payable on this claim.' : 'Amounts show once the claim is assessed.'}</p>
      ) : (
        <>
          <div className="split" aria-hidden="true">
            <i className="k1" style={share(plan)} />
            <i className="k2" style={share(coPay)} />
            <i className="k3" style={share(notCovered)} />
          </div>
          <div className="key">
            <span className="a">Plan pays {money(plan)}</span>
            <span className="b">Your co-payment {money(coPay)}</span>
            <span className="c">Not covered or above a limit {money(notCovered)}</span>
          </div>
          <table>
            <thead>
              <tr>
                <th>Item</th>
                <th className="num">Billed</th>
                <th className="num">Allowed</th>
              </tr>
            </thead>
            <tbody>
              {items.map((item, index) => (
                <tr key={index}>
                  <td>{item.item}</td>
                  <td className="num">{money(item.billed)}</td>
                  <td className="num">{money(item.approved)}</td>
                </tr>
              ))}
              <tr>
                <td>
                  <b>Total bill</b>
                </td>
                <td className="num">
                  <b>{money(claim.billed)}</b>
                </td>
                <td />
              </tr>
            </tbody>
          </table>
        </>
      )}
      <h3>Progress</h3>
      <ol className="tl">
        {steps.map(([label, date, done]) => (
          <li key={label} className={done ? 'done' : ''}>
            <b>{label}</b> {date && <span className="muted small">{day(date)}</span>}
            {!done && <span className="sr"> (not yet)</span>}
          </li>
        ))}
      </ol>
    </>
  )
}
