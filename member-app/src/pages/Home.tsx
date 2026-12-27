import { Link } from 'react-router-dom'
import { ClaimTable, LimitBar, LoadError, Loading, useTitle } from '../components'
import { useData } from '../data'
import { day, firstName, money } from '../format'
import { usePortal } from '../portal'
import { coverStates, isOpenClaim, isOpenLetter } from '../rules'
import type { Claim, LetterRow } from '../types'

export function Home() {
  const { config, me } = usePortal()
  useTitle('Home', config.brandName)
  const claims = useData<Claim[]>('claims')
  const letters = useData<LetterRow[]>('letters')
  const { policy, people } = me
  const active = people.filter((person) => person.state === 'Active')
  const principal = people[0]
  const plan = policy.planName ?? 'Your'

  const waitingClaims = claims.data?.filter((claim) => claim.status === 'InfoNeeded') ?? []
  const waitingLetters = letters.data?.filter((letter) => letter.status === 'InfoNeeded') ?? []
  const loadedBoth = claims.data && letters.data

  return (
    <>
      <section className="hero band">
        <div className="wrap">
          <div>
            <p className="small strong">Good to see you, {firstName(policy.name)}</p>
            <h1>{policy.state === 'Active' ? `${plan} cover for ${active.length} ${active.length === 1 ? 'person' : 'people'}` : `${plan} cover: ${coverStates[policy.state][0].toLowerCase()}`}</h1>
            <p>
              Policy {policy.policyNo}{' '}
              {policy.state === 'Active' ? `is active until ${day(policy.endDate)}.` : policy.state === 'NotStarted' ? `starts on ${day(policy.startDate)}.` : policy.state === 'Ended' ? `ended on ${day(principal?.endedOn ?? policy.endDate)}.` : 'is suspended. Please contact us.'}
            </p>
            <div className="figs">
              <div>
                <b>{principal?.limitLeft == null ? 'None' : money(Math.round(principal.limitLeft))}</b>
                <span>{principal?.limitLeft == null ? 'annual limit on your plan' : 'your limit left this year'}</span>
              </div>
              <div>
                <b>{claims.data ? claims.data.filter(isOpenClaim).length : '–'}</b>
                <span>claims in progress</span>
              </div>
              <div>
                <b>{letters.data ? letters.data.filter((letter) => isOpenLetter(letter.status)).length : '–'}</b>
                <span>letter requests open</span>
              </div>
            </div>
            <div className="row actions">
              {active.length > 0 && (
                <Link className="btn" to="/letters?new">
                  Request a guarantee letter
                </Link>
              )}
              <Link className="btn ghost" to="/claims">
                View claims
              </Link>
            </div>
          </div>
          <div className="mcard" role="group" aria-label="Digital member card">
            <div className="row between">
              <div className="chip" />
              <b>{config.brandName}</b>
            </div>
            <div>
              <div className="id">{policy.memberNo}</div>
              <div className="nm">{policy.name}</div>
            </div>
            <div className="meta">
              <span>{policy.planName}</span>
              <span>{policy.payor}</span>
              <span>Valid to {day(policy.endDate)}</span>
            </div>
          </div>
        </div>
      </section>
      <section className="band">
        <div className="wrap grid g2">
          <div className="card">
            <h2 className="h3">Needs your attention</h2>
            {claims.error || letters.error ? (
              <LoadError
                message={claims.error ?? letters.error ?? ''}
                retry={() => {
                  void claims.reload()
                  void letters.reload()
                }}
              />
            ) : !loadedBoth ? (
              <Loading what="your claims and letters" />
            ) : waitingClaims.length + waitingLetters.length === 0 ? (
              <p className="muted">Nothing needs you right now.</p>
            ) : (
              <ul className="todo">
                {waitingLetters.map((letter) => (
                  <li key={letter.ref}>
                    <b>
                      Letter request {letter.ref} for {firstName(letter.patient)} needs information
                    </b>
                    <p className="muted small">{letter.note}</p>
                    <Link className="btn sm ghost" to={`/letters/${letter.ref}`}>
                      Open
                    </Link>
                  </li>
                ))}
                {waitingClaims.map((claim) => (
                  <li key={claim.claimNo}>
                    <b>
                      Claim {claim.claimNo} for {firstName(claim.patient)} is waiting for documents
                    </b>
                    <p className="muted small">{claim.hospital}</p>
                    <Link className="btn sm ghost" to={`/claims/${claim.claimNo}`}>
                      Open
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div className="card">
            <h2 className="h3">Limit used this policy year</h2>
            {active.map((person) => (
              <LimitBar key={person.coverId} person={person} label={person.name ?? ''} />
            ))}
            {active.length === 0 && <p className="muted">No one on this policy is covered today.</p>}
          </div>
        </div>
        <div className="wrap after">
          <div className="card">
            <div className="row between">
              <h2 className="h3">Recent claims</h2>
              <Link className="small strong" to="/claims">
                All claims
              </Link>
            </div>
            {claims.data ? <ClaimTable claims={claims.data.slice(0, 4)} /> : !claims.error && <Loading what="your claims" />}
          </div>
        </div>
      </section>
    </>
  )
}
