import { useState, type FormEvent } from 'react'
import { useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { api, ApiError } from '../api'
import { Facts, Field, LoadError, Loading, Panel, Pill, useTitle } from '../components'
import { reload, useData } from '../data'
import { day, fileSize, money, nights } from '../format'
import { copyText, isNative, saveFile } from '../platform'
import { usePortal } from '../portal'
import { admissionTypes, DOCUMENT_TYPES, documentError, isOpenLetter, letterStatuses } from '../rules'
import type { LetterDetail, LetterRow } from '../types'
import { LetterWizard } from './LetterWizard'

const problem = (error: unknown) => (error instanceof ApiError ? error.message : 'Something went wrong. Please try again.')

export function Letters() {
  const { config, me } = usePortal()
  useTitle('Guarantee letters', config.brandName)
  const { reference } = useParams()
  const [query] = useSearchParams()
  const navigate = useNavigate()
  const letters = useData<LetterRow[]>('letters')
  const making = query.get('new')
  const canAsk = me.people.some((person) => person.state === 'Active')

  return (
    <section className="band">
      <div className="wrap">
        <div className="row between">
          <h1 className="tight">Guarantee letters</h1>
          {making == null && canAsk && (
            <button className="btn" onClick={() => navigate('/letters?new')}>
              New request
            </button>
          )}
        </div>
        <p className="muted lead">
          A guarantee letter tells a network hospital that the plan will pay for a planned admission, so you don’t pay up front. Send your request well before the admission. In an emergency, go to the hospital: it contacts us directly.
        </p>
        {making != null && canAsk && <LetterWizard key={making} person={making} onClose={() => navigate('/letters', { replace: true })} />}
        <h2 className="next">Your letters and requests</h2>
        {letters.error && <LoadError message={letters.error} retry={letters.reload} />}
        {!letters.data ? (
          !letters.error && <Loading what="your letters" />
        ) : letters.data.length === 0 ? (
          <p className="muted">No letters or requests yet.</p>
        ) : (
          <table className="stack">
            <thead>
              <tr>
                <th>Reference</th>
                <th>Patient</th>
                <th>Hospital</th>
                <th>Admission</th>
                <th>Status</th>
                <th>
                  <span className="sr">Open</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {letters.data.map((letter) => (
                <tr key={letter.ref}>
                  <td data-l="Reference">
                    <b>{letter.ref}</b>
                    <br />
                    <span className="muted small">{letter.sentOn ? `Sent ${day(letter.sentOn)}` : `Requested by the hospital, issued ${day(letter.issuedOn)}`}</span>
                  </td>
                  <td data-l="Patient">{letter.patient}</td>
                  <td data-l="Hospital">{letter.hospital}</td>
                  <td data-l="Admission">{day(letter.admissionDate)}</td>
                  <td data-l="Status">
                    <Pill of={letterStatuses[letter.status]} />
                  </td>
                  <td data-l="">
                    <button className={letter.status === 'Approved' ? 'btn sm' : 'btn sm ghost'} aria-label={`Open ${letter.ref}`} onClick={() => navigate(`/letters/${encodeURIComponent(letter.ref)}`)}>
                      {letter.status === 'Approved' ? 'View letter' : 'Details'}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
      {reference && <LetterPanel key={reference} reference={reference} onClose={() => navigate('/letters')} />}
    </section>
  )
}

function LetterPanel({ reference, onClose }: { reference: string; onClose: () => void }) {
  const path = `letters/${encodeURIComponent(reference)}`
  const { data, error, reload: again } = useData<LetterDetail>(path)
  const refresh = () => Promise.all([again(), reload('letters')])
  return (
    <Panel label={`Guarantee letter ${reference}`} centre onClose={onClose}>
      <div className="noprint">
        <p className="muted small tight">Guarantee letter</p>
        <h2>{reference}</h2>
      </div>
      {error ? <LoadError message={error} retry={again} /> : !data ? <Loading what="the letter" /> : <LetterBody detail={data} path={path} refresh={refresh} />}
    </Panel>
  )
}

function LetterBody({ detail, path, refresh }: { detail: LetterDetail; path: string; refresh: () => Promise<unknown> }) {
  const { letter, events, documents } = detail
  const question = letter.status === 'InfoNeeded' ? events.filter((event) => event.status === 'InfoNeeded').at(-1)?.note : null
  const refusal = letter.status === 'Rejected' ? events.filter((event) => event.status === 'Rejected').at(-1)?.note : null
  const open = isOpenLetter(letter.status)
  return (
    <>
      <div className="row noprint">
        <Pill of={letterStatuses[letter.status]} />
        <span className="small muted">
          {letter.patient} · {letter.hospital}
        </span>
      </div>
      {letter.status === 'Approved' ? (
        <IssuedLetter detail={detail} path={path} />
      ) : (
        <>
          {(question || refusal) && <p className="card notice">{question ?? refusal}</p>}
          <Facts
            rows={[
              ['Patient', letter.patient],
              ['Hospital', letter.hospital],
              ['Admission', `${day(letter.admissionDate)}${letter.nights == null ? '' : `, ${nights(letter.nights)}`}`],
              ['Type', letter.admissionType && admissionTypes[letter.admissionType]],
              ['Reason', letter.reason],
              ['Doctor', letter.doctor],
              ['Estimate', letter.estimate != null && money(letter.estimate)],
              ['Documents', documents.length > 0 && documents.map((file) => `${file.fileName} (${fileSize(file.bytes)})`).join(', ')],
            ]}
          />
          {letter.status === 'InfoNeeded' && <Reply path={path} refresh={refresh} />}
          {open && letter.status !== 'InfoNeeded' && <p className="muted small">The letter appears here once we have approved it.</p>}
        </>
      )}
      {open && <AddDocument path={path} refresh={refresh} />}
      {events.length > 0 && (
        <div className="noprint">
          <h3>Progress</h3>
          <ol className="tl">
            {events.map((event, index) => (
              <li key={index} className="done">
                <b>{event.byMember && index > 0 ? 'You replied' : letterStatuses[event.status][0]}</b> <span className="muted small">{day(event.at)}</span>
                {event.note && <p className="small muted">{event.note}</p>}
              </li>
            ))}
            {letter.issuedOn && letter.status === 'Approved' && (
              <li className="done">
                <b>Approved</b> <span className="muted small">{day(letter.issuedOn)}</span>
              </li>
            )}
            {open && (
              <li>
                <b>Approved, letter ready</b>
                <span className="sr"> (not yet)</span>
              </li>
            )}
          </ol>
        </div>
      )}
    </>
  )
}

function Reply({ path, refresh }: { path: string; refresh: () => Promise<unknown> }) {
  const { toast } = usePortal()
  const [note, setNote] = useState('')
  const [error, setError] = useState<string>()
  const [busy, setBusy] = useState(false)
  const send = async (event: FormEvent) => {
    event.preventDefault()
    if (busy) return
    if (!note.trim()) return setError('Write a short answer.')
    setBusy(true)
    try {
      await api.post(`${path}/reply`, { note })
      toast('Your answer is sent')
      await refresh()
    } catch (failure) {
      setError(problem(failure))
      setBusy(false)
    }
  }
  return (
    <form onSubmit={(event) => void send(event)} className="answer">
      <Field label="Your answer" error={error} hint="Add any document below first, then send your answer.">
        {(props) => <textarea {...props} value={note} maxLength={1000} onChange={(event) => setNote(event.target.value)} />}
      </Field>
      <button className="btn" disabled={busy}>
        Send answer
      </button>
    </form>
  )
}

function AddDocument({ path, refresh }: { path: string; refresh: () => Promise<unknown> }) {
  const { config, toast } = usePortal()
  const [error, setError] = useState<string>()
  const [busy, setBusy] = useState(false)
  const add = async (input: HTMLInputElement) => {
    const file = input.files?.[0]
    if (!file) return
    const wrong = documentError(file, config.maxDocumentMegabytes)
    setError(wrong ?? undefined)
    if (!wrong) {
      setBusy(true)
      try {
        await api.upload(`${path}/documents`, file)
        toast('Document added')
        await refresh()
      } catch (failure) {
        setError(problem(failure))
      } finally {
        setBusy(false)
      }
    }
    input.value = ''
  }
  return (
    <div className="noprint next">
      <Field label="Add a document" error={error} hint={busy ? 'Sending…' : `PDF, JPG or PNG, up to ${config.maxDocumentMegabytes} MB`}>
        {(props) => <input {...props} type="file" accept={DOCUMENT_TYPES} disabled={busy} onChange={(event) => void add(event.currentTarget)} />}
      </Field>
    </div>
  )
}

/** The facts of an issued letter: the same as the PDF (LetterPdf.Lines on the server). */
function useLetterFacts({ letter, validUntil }: LetterDetail): [string, string | null | undefined | false][] {
  const { me } = usePortal()
  const { policy } = me
  return [
    ['Patient', letter.patient],
    ['Member ID', `${policy.memberNo}-${letter.coverId}`],
    ['Date of birth', letter.dateOfBirth && day(letter.dateOfBirth)],
    ['Relationship', letter.coverId !== '00' && letter.relationship],
    ['Principal member', letter.coverId !== '00' && policy.name],
    ['Policy', policy.policyNo],
    ['Plan', policy.planName],
    ['Insurer', policy.payor],
    ['Hospital', letter.hospital],
    ['Admission', letter.admissionDate && `${day(letter.admissionDate)}${letter.nights == null ? '' : `, about ${nights(letter.nights)}`}`],
    ['Reason given', letter.reason],
    ['Treating doctor', letter.doctor],
    ['Room entitlement', policy.roomType],
    ['Letter for', letter.purpose],
    ['Guaranteed up to', letter.amount == null ? 'As stated in the hospital’s letter' : money(letter.amount, 2)],
    ['Valid for admission', validUntil && `${day(letter.admissionDate)} to ${day(validUntil)}`],
  ]
}

function IssuedLetter({ detail, path }: { detail: LetterDetail; path: string }) {
  const { config, toast } = usePortal()
  const { letter } = detail
  const facts = useLetterFacts(detail).filter((fact): fact is [string, string] => !!fact[1])
  const [busy, setBusy] = useState(false)

  const download = async () => {
    setBusy(true)
    try {
      await saveFile(await api.blob(`${path}/pdf`), `${letter.letterNo}.pdf`)
    } catch (failure) {
      toast(problem(failure))
    } finally {
      setBusy(false)
    }
  }
  const copy = async () => {
    try {
      await copyText([`${config.brandName}: letter of guarantee (member copy)`, `Letter ${letter.letterNo}, issued ${day(letter.issuedOn)}`, ...facts.map(([label, value]) => `${label}: ${value}`)].join('\n'))
      toast('Copied')
    } catch {
      toast('Copying isn’t allowed here. Select the text instead.')
    }
  }

  return (
    <>
      <div className="row actions noprint">
        <button className="btn" disabled={busy} onClick={() => void download()}>
          {isNative ? 'Share PDF' : 'Download PDF'}
        </button>
        {!isNative && (
          <button className="btn ghost" onClick={() => window.print()}>
            Print
          </button>
        )}
        <button className="btn ghost" onClick={() => void copy()}>
          Copy text
        </button>
      </div>
      <div className="letter">
        <div className="lh">
          <b>{config.brandName}</b>
          <span>
            Letter {letter.letterNo}
            <br />
            Issued {day(letter.issuedOn)}
          </span>
        </div>
        <h3>Letter of guarantee: member copy</h3>
        <p>This is your copy of the guarantee letter issued to {letter.hospital}. The hospital works from the letter we send it. If the two differ, the hospital’s letter applies.</p>
        <Facts rows={facts} />
        <p className="small">Your plan’s terms and limits apply. Co-payments, personal and non-medical items, and anything above the guaranteed amount without a further approval are yours to pay at discharge.</p>
      </div>
    </>
  )
}
