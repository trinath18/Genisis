import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError, auth } from '../api'
import { BrandMark, Field, Support, useTitle } from '../components'
import type { PortalConfig } from '../types'

export function SignIn({ config, expired, onSignedIn }: { config: PortalConfig; expired?: boolean; onSignedIn: () => void }) {
  useTitle('Sign in', config.brandName)
  const [memberNo, setMemberNo] = useState('')
  const [dateOfBirth, setDateOfBirth] = useState('')
  const [code, setCode] = useState('')
  const [challenge, setChallenge] = useState<{ challengeId: string; expiresInMinutes: number } | null>(null)
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState(false)
  const [resent, setResent] = useState(false)
  const codeBox = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (challenge) codeBox.current?.focus()
  }, [challenge])

  const run = async (work: () => Promise<void>) => {
    setBusy(true)
    setError(null)
    try {
      await work()
    } catch (problem) {
      setError(problem instanceof ApiError ? problem : new ApiError(0, 'Something went wrong. Please try again.'))
    } finally {
      setBusy(false)
    }
  }

  const sendCode = (again: boolean) =>
    run(async () => {
      setChallenge(await auth.start(memberNo, dateOfBirth))
      setCode('')
      setResent(again)
    })

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (busy) return
    if (!challenge) void sendCode(false)
    else
      void run(async () => {
        await auth.verify(challenge.challengeId, code)
        onSignedIn()
      })
  }

  const general = error && !Object.keys(error.fields).length ? error.message : null
  return (
    <div className="signin">
      <section className="art">
        <div className="brand">
          <BrandMark />
          <span>{config.brandName}</span>
        </div>
        <div>
          <p className="big">
            Your cover,{' '}
            <br />
            your claims,{' '}
            <br />
            one place.
          </p>
          <p className="pitch">See your plan and family membership, follow every claim, and request a hospital guarantee letter before you are admitted.</p>
        </div>
        <p className="small">
          <Support config={config} />
        </p>
      </section>
      <main className="form">
        <h1>{challenge ? 'Enter your code' : 'Sign in'}</h1>
        {expired && !challenge && <p className="card notice">You’ve been signed out. Sign in again to carry on.</p>}
        <form onSubmit={submit} noValidate>
          {challenge ? (
            <>
              <p className="muted">
                If those details match a membership, we’ve sent a six-digit code to its registered email. It works for {challenge.expiresInMinutes} minutes.
              </p>
              <Field label="Six-digit code">
                {(props) => (
                  <input {...props} ref={codeBox} value={code} onChange={(event) => setCode(event.target.value.replace(/\D/g, '').slice(0, 6))} inputMode="numeric" autoComplete="one-time-code" />
                )}
              </Field>
            </>
          ) : (
            <>
              <p className="muted">Use the member ID on your card.</p>
              <Field label="Member ID" error={error?.fields.memberNo}>
                {(props) => <input {...props} value={memberNo} onChange={(event) => setMemberNo(event.target.value)} autoComplete="username" autoCapitalize="characters" spellCheck={false} maxLength={30} />}
              </Field>
              <Field label="Principal member’s date of birth" error={error?.fields.dateOfBirth}>
                {(props) => <input {...props} type="date" value={dateOfBirth} onChange={(event) => setDateOfBirth(event.target.value)} autoComplete="bday" />}
              </Field>
            </>
          )}
          <div role="alert" className="err">
            {general}
          </div>
          <button className="btn full" disabled={busy || (challenge !== null && code.length < 6)}>
            {challenge ? 'Sign in' : 'Continue'}
          </button>
        </form>
        {challenge && (
          <>
            <div className="row">
              <button className="link" disabled={busy} onClick={() => void sendCode(true)}>
                Send a new code
              </button>
              <button
                className="link"
                onClick={() => {
                  setChallenge(null)
                  setError(null)
                }}
              >
                Change details
              </button>
            </div>
            <p className="hint" role="status">
              {resent && 'A new code is on its way. Older codes no longer work.'}
            </p>
            <p className="hint">
              No code? Check your spam folder. If your registered email is out of date, contact us
              {config.supportEmail || config.supportPhone ? ' on ' : '.'}
              <Support config={config} />
            </p>
          </>
        )}
      </main>
    </div>
  )
}
