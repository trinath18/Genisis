import { Link } from 'react-router-dom'
import { Facts, LimitBar, Pill, useTitle } from '../components'
import { age, day, initials } from '../format'
import { usePortal } from '../portal'
import { coverStates } from '../rules'

export function Family() {
  const { config, me } = usePortal()
  useTitle('Family', config.brandName)
  const active = me.people.filter((person) => person.state === 'Active').length
  const others = me.people.length - active
  return (
    <section className="band">
      <div className="wrap">
        <h1>Your family on this policy</h1>
        <p className="muted">
          {active} active {active === 1 ? 'member' : 'members'}
          {others > 0 && ` and ${others} not covered today`}.
        </p>
        <div className="grid g2">
          {me.people.map((person) => (
            <article className="card" key={person.coverId}>
              <div className="row between">
                <div className="row">
                  <span className="avatar" aria-hidden="true">
                    {initials(person.name)}
                  </span>
                  <div>
                    <h2 className="h3 tight">{person.name}</h2>
                    <span className="muted small">{person.relationship}</span>
                  </div>
                </div>
                <Pill of={coverStates[person.state]} />
              </div>
              <Facts
                rows={[
                  ['Member ID', `${me.policy.memberNo}-${person.coverId}`],
                  ['Date of birth', person.dateOfBirth && `${day(person.dateOfBirth)} (age ${age(person.dateOfBirth, me.today)})`],
                  ['Covered since', person.coveredSince && day(person.coveredSince)],
                  person.state === 'Ended' ? ['Cover ended', day(person.endedOn)] : ['Cover ends', day(person.coverEnds)],
                ]}
              />
              {person.state === 'Active' && <LimitBar person={person} label="Limit used" />}
              <div className="row actions">
                <Link className="btn sm ghost" to={`/claims?person=${person.coverId}`}>
                  {person.state === 'Ended' ? 'See past claims' : 'See claims'}
                </Link>
                {person.state === 'Active' && (
                  <Link className="btn sm" to={`/letters?new=${person.coverId}`}>
                    Request letter
                  </Link>
                )}
              </div>
            </article>
          ))}
        </div>
      </div>
    </section>
  )
}
