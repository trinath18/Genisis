import { useState } from 'react'
import { Bar, Field, LoadError, Loading, useTitle } from '../components'
import { useData } from '../data'
import { day, money, parseDay } from '../format'
import { usePortal } from '../portal'
import type { Benefit, Hospital } from '../types'

/** The schedule holds an amount either as a number or as words, such as "As Charged". */
const amount = (text: string | null) => {
  if (!text) return null
  const value = Number(text.replace(/,/g, ''))
  return Number.isFinite(value) ? money(value) : text
}

export function Plan() {
  const { config, me } = usePortal()
  const { policy } = me
  useTitle('Plan', config.brandName)
  const benefits = useData<Benefit[]>('me/benefits')
  const hospitals = useData<Hospital[]>('me/hospitals')
  const [search, setSearch] = useState('')

  const start = policy.startDate && parseDay(policy.startDate).getTime()
  const end = policy.endDate && parseDay(policy.endDate).getTime()
  const passed = start && end && end > start ? Math.min(1, Math.max(0, (parseDay(me.today).getTime() - start) / (end - start))) : null
  const text = search.trim().toLowerCase()
  const found = hospitals.data?.filter((h) => !text || [h.name, h.town, h.state].join(' ').toLowerCase().includes(text)) ?? []

  return (
    <section className="band">
      <div className="wrap">
        <h1>{policy.planName}</h1>
        <div className="grid g3 facts-row">
          <div className="card">
            <span className="muted small">Policy</span>
            <p className="fig">{policy.policyNo}</p>
            <span className="small">{policy.groupCompany ?? policy.payor}</span>
          </div>
          <div className="card">
            <span className="muted small">Valid</span>
            <p className="fig">
              {day(policy.startDate)} to {day(policy.endDate)}
            </p>
            {passed != null && (
              <>
                <Bar value={passed} label="Policy year passed" />
                <span className="small muted">{Math.round(passed * 100)}% of the policy year has passed</span>
              </>
            )}
          </div>
          <div className="card">
            <span className="muted small">Hospitals</span>
            <p className="fig">{policy.panelOnly ? 'Panel hospitals only' : 'Open choice'}</p>
            <span className="small">
              {policy.roomType && `${policy.roomType} room. `}
              Guarantee letters are for the hospitals listed below.
            </span>
          </div>
        </div>
        <h2>Benefits and limits</h2>
        {benefits.error ? (
          <LoadError message={benefits.error} retry={benefits.reload} />
        ) : !benefits.data ? (
          <Loading what="your benefits" />
        ) : benefits.data.length === 0 ? (
          <p className="muted">Your benefit schedule isn’t available here yet. Please contact us for a copy.</p>
        ) : (
          <table className="stack">
            <thead>
              <tr>
                <th>Benefit</th>
                <th>Cover</th>
                <th>Per disability</th>
                <th>Days</th>
              </tr>
            </thead>
            <tbody>
              {benefits.data.map((benefit, index) => (
                <tr key={index}>
                  <td data-l="Benefit">
                    <b>{benefit.name}</b>
                  </td>
                  <td data-l="Cover">{amount(benefit.amount) ?? '—'}</td>
                  <td data-l="Per disability">{amount(benefit.perDisability) ?? '—'}</td>
                  <td data-l="Days">{benefit.days ? `Up to ${benefit.days}` : '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
        <h2 className="next">Network hospitals</h2>
        {hospitals.error ? (
          <LoadError message={hospitals.error} retry={hospitals.reload} />
        ) : !hospitals.data ? (
          <Loading what="the hospitals" />
        ) : (
          <>
            <div className="narrow">
              <Field label="Search hospitals">{(props) => <input {...props} type="search" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Name, town or state" />}</Field>
            </div>
            <p className="muted small" role="status">
              {found.length} {found.length === 1 ? 'hospital' : 'hospitals'}
              {found.length > 100 && '. Showing the first 100: search to narrow the list'}
            </p>
            {found.length > 0 && (
              <table className="stack">
                <thead>
                  <tr>
                    <th>Hospital</th>
                    <th>Area</th>
                    <th>Address</th>
                    <th>Phone</th>
                  </tr>
                </thead>
                <tbody>
                  {found.slice(0, 100).map((hospital) => (
                    <tr key={hospital.code}>
                      <td data-l="Hospital">
                        <b>{hospital.name}</b>
                      </td>
                      <td data-l="Area">{[hospital.town, hospital.state].filter(Boolean).join(', ')}</td>
                      <td data-l="Address">{hospital.address}</td>
                      <td data-l="Phone">{hospital.phone && <a href={`tel:${hospital.phone.replace(/[^+\d]/g, '')}`}>{hospital.phone}</a>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </>
        )}
      </div>
    </section>
  )
}
