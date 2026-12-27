import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, ApiError } from '../api'
import { Facts, Field, LoadError, Loading } from '../components'
import { reload, useData } from '../data'
import { addDays, day, money, nights } from '../format'
import { usePortal } from '../portal'
import { admissionTypes, blankLetter, coverStates, DOCUMENT_TYPES, documentError, letterErrors, type LetterForm } from '../rules'
import type { AdmissionType, Hospital, LetterRequest } from '../types'

const STEPS = ['Who is it for', 'Admission details', 'Review and send']

/** New guarantee letter request. `person` is a cover number to start with, or empty to ask. */
export function LetterWizard({ person, onClose }: { person: string; onClose: () => void }) {
  const { config, me, toast } = usePortal()
  const navigate = useNavigate()
  const hospitals = useData<Hospital[]>('me/hospitals')
  const chosen = me.people.find((p) => p.coverId === person && p.state === 'Active')
  const [step, setStep] = useState(chosen ? 2 : 1)
  const [form, setForm] = useState<LetterForm>(blankLetter(chosen?.coverId))
  const [errors, setErrors] = useState<Partial<Record<string, string>>>({})
  const [file, setFile] = useState<File | null>(null)
  const [failure, setFailure] = useState<string>()
  const [busy, setBusy] = useState(false)
  const box = useRef<HTMLDivElement>(null)
  const first = useRef(true)

  useEffect(() => {
    // each step starts at the top, with the reader told where they are
    if (!first.current) box.current?.querySelector<HTMLElement>('h2')?.focus()
    first.current = false
    box.current?.scrollIntoView({ block: 'start' })
  }, [step])

  const set = (change: Partial<LetterForm>) => {
    setForm((now) => ({ ...now, ...change }))
    setErrors((now) => Object.fromEntries(Object.entries(now).filter(([field]) => !(field in change))))
  }
  const patient = me.people.find((p) => p.coverId === form.coverId)
  const hospital = hospitals.data?.find((h) => h.code === form.hospitalCode)

  const review = (event: FormEvent) => {
    event.preventDefault()
    const found: Partial<Record<string, string>> = letterErrors(form, me.today)
    const wrongFile = file && documentError(file, config.maxDocumentMegabytes)
    if (wrongFile) found.file = wrongFile
    setErrors(found)
    if (Object.keys(found).length === 0) setStep(3)
    else setTimeout(() => box.current?.querySelector<HTMLElement>('[aria-invalid]')?.focus())
  }

  const send = async () => {
    setBusy(true)
    setFailure(undefined)
    const request: LetterRequest = { ...form, nights: Number(form.nights), estimate: Number(form.estimate) }
    let ref: string
    try {
      ref = (await api.post<{ ref: string }>('letters', request)).ref
    } catch (error) {
      setBusy(false)
      if (error instanceof ApiError && Object.keys(error.fields).length) {
        setErrors(error.fields)
        setStep(error.fields.coverId ? 1 : 2)
      }
      setFailure(error instanceof ApiError ? error.message : 'Something went wrong. Please try again.')
      return
    }
    // the request is in; a document that fails can be added again from its page
    let message = `Request ${ref} sent`
    if (file)
      try {
        await api.upload(`letters/${ref}/documents`, file)
      } catch {
        message = `Request ${ref} sent, but the document wasn’t. Please add it here.`
      }
    void reload('letters')
    toast(message)
    navigate(`/letters/${ref}`, { replace: true })
  }

  const estimate = Number(form.estimate)
  const left = patient?.limitLeft ?? null
  return (
    <div className="card wizard" ref={box}>
      <div className="row between">
        <h2 className="tight" tabIndex={-1}>
          New request: {STEPS[step - 1]!.toLowerCase()}
        </h2>
        <button className="link" onClick={onClose}>
          Cancel
        </button>
      </div>
      <ol className="steps">
        {STEPS.map((label, index) => (
          <li key={label} className={step > index ? 'on' : ''} aria-current={step === index + 1 ? 'step' : undefined}>
            {index + 1}. {label}
          </li>
        ))}
      </ol>
      {failure && (
        <p className="card notice" role="alert">
          {failure}
        </p>
      )}

      {step === 1 && (
        <>
          <div className="pick" role="group" aria-label="Choose the patient">
            {me.people.map((p) => (
              <button key={p.coverId} aria-pressed={form.coverId === p.coverId} disabled={p.state !== 'Active'} onClick={() => set({ coverId: p.coverId })}>
                <span>
                  <b>{p.name}</b>
                  <br />
                  <span className="small muted">
                    {p.relationship} · {me.policy.memberNo}-{p.coverId}
                  </span>
                </span>
                <span className="small end">
                  {p.state === 'Active' ? (p.limitLeft == null ? 'No annual limit' : `${money(p.limitLeft)} limit left`) : p.state === 'Ended' ? `Cover ended ${day(p.endedOn)}` : coverStates[p.state][0]}
                </span>
              </button>
            ))}
          </div>
          <div className="row actions">
            <button className="btn" disabled={!patient} onClick={() => setStep(2)}>
              Continue
            </button>
          </div>
        </>
      )}

      {step === 2 &&
        (hospitals.error ? (
          <LoadError message={hospitals.error} retry={hospitals.reload} />
        ) : !hospitals.data ? (
          <Loading what="the hospitals" />
        ) : (
          <form onSubmit={review} noValidate>
            <p>
              For <b>{patient?.name}</b> ·{' '}
              <button type="button" className="link" onClick={() => setStep(1)}>
                change
              </button>
            </p>
            <div className="fields">
              <Field label="Network hospital" error={errors.hospitalCode} hint="Only hospitals your plan works with are listed.">
                {(props) => (
                  <select {...props} value={form.hospitalCode} onChange={(event) => set({ hospitalCode: event.target.value })}>
                    <option value="">Choose a hospital</option>
                    {hospitals.data!.map((h) => (
                      <option key={h.code} value={h.code}>
                        {[h.name, h.town].filter(Boolean).join(', ')}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
              <Field label="Admission type">
                {(props) => (
                  <select {...props} value={form.admissionType} onChange={(event) => set({ admissionType: event.target.value as AdmissionType })}>
                    {Object.entries(admissionTypes).map(([type, label]) => (
                      <option key={type} value={type}>
                        {label}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
              <Field label="Admission date" error={errors.admissionDate}>
                {(props) => <input {...props} type="date" min={me.today} max={addDays(me.today, 90)} value={form.admissionDate} onChange={(event) => set({ admissionDate: event.target.value })} />}
              </Field>
              <Field label="Expected nights in hospital" error={errors.nights}>
                {(props) => <input {...props} inputMode="numeric" value={form.nights} onChange={(event) => set({ nights: event.target.value })} />}
              </Field>
              <Field label="Reason for admission" error={errors.reason} wide>
                {(props) => <textarea {...props} value={form.reason} maxLength={500} placeholder="For example: knee arthroscopy, as advised by the orthopaedic surgeon" onChange={(event) => set({ reason: event.target.value })} />}
              </Field>
              <Field label="Treating doctor (optional)">{(props) => <input {...props} value={form.doctor} maxLength={120} onChange={(event) => set({ doctor: event.target.value })} />}</Field>
              <Field label={`Hospital’s cost estimate (${config.currency})`} error={errors.estimate} hint="From the hospital’s pre-admission quote.">
                {(props) => <input {...props} inputMode="decimal" value={form.estimate} onChange={(event) => set({ estimate: event.target.value.replace(/[^\d.]/g, '') })} />}
              </Field>
              <Field label="Contact phone (optional)" error={errors.phone}>
                {(props) => <input {...props} type="tel" autoComplete="tel" maxLength={30} value={form.phone} onChange={(event) => set({ phone: event.target.value })} />}
              </Field>
              <Field label="Doctor’s note or quote (optional)" error={errors.file} hint={file ? `Chosen: ${file.name}` : `PDF, JPG or PNG, up to ${config.maxDocumentMegabytes} MB`}>
                {(props) => (
                  <input
                    {...props}
                    type="file"
                    accept={DOCUMENT_TYPES}
                    onChange={(event) => {
                      setFile(event.target.files?.[0] ?? null)
                      setErrors((now) => ({ ...now, file: undefined }))
                    }}
                  />
                )}
              </Field>
            </div>
            <div className="row actions">
              <button type="button" className="btn ghost" onClick={() => setStep(1)}>
                Back
              </button>
              <button className="btn">Review</button>
            </div>
          </form>
        ))}

      {step === 3 && (
        <>
          <Facts
            rows={[
              ['Patient', `${patient?.name} (${me.policy.memberNo}-${form.coverId})`],
              ['Hospital', hospital?.name],
              ['Admission', `${day(form.admissionDate)}, ${admissionTypes[form.admissionType].toLowerCase()}, ${nights(Number(form.nights))}`],
              ['Reason', form.reason.trim()],
              ['Doctor', form.doctor.trim()],
              ['Phone', form.phone.trim()],
              ['Estimate', money(estimate)],
              ['Limit left', left == null ? 'No annual limit' : money(left)],
              ['Document', file?.name],
            ]}
          />
          {left != null && estimate > left && <p className="card notice">The estimate is above the limit left, so a letter could cover at most {money(Math.max(0, left))}.</p>}
          <p className="small muted">We check every request against your plan before a letter is issued. Any co-payment, and anything the plan doesn’t cover, is yours to pay at discharge.</p>
          <div className="row actions">
            <button className="btn ghost" disabled={busy} onClick={() => setStep(2)}>
              Edit
            </button>
            <button className="btn" disabled={busy} onClick={() => void send()}>
              {busy ? 'Sending…' : 'Send request'}
            </button>
          </div>
        </>
      )}
    </div>
  )
}
