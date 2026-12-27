import { useCallback, useEffect, useRef, useState } from 'react'
import { Navigate, NavLink, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { ApiError, auth, refresh, setSignedOutHandler } from './api'
import { BrandMark, LoadError, Loading } from './components'
import { clearData, useData } from './data'
import { initials, setCurrency } from './format'
import { Claims } from './pages/Claims'
import { Family } from './pages/Family'
import { Home } from './pages/Home'
import { Letters } from './pages/Letters'
import { Plan } from './pages/Plan'
import { SignIn } from './pages/SignIn'
import { PortalContext } from './portal'
import type { Overview, PortalConfig } from './types'

const NAV = [
  ['/', 'Home'],
  ['/plan', 'Plan'],
  ['/family', 'Family'],
  ['/claims', 'Claims'],
  ['/letters', 'Letters'],
] as const

type State = { at: 'starting' } | { at: 'failed'; message: string } | { at: 'signed-out' | 'signed-in'; config: PortalConfig; expired?: boolean }

export function App() {
  const [state, setState] = useState<State>({ at: 'starting' })

  const start = useCallback(async () => {
    setState({ at: 'starting' })
    try {
      const [config, signedIn] = await Promise.all([auth.config<PortalConfig>(), refresh()])
      setCurrency(config.currency)
      setState({ at: signedIn ? 'signed-in' : 'signed-out', config })
    } catch (error) {
      setState({ at: 'failed', message: error instanceof ApiError ? error.message : 'Something went wrong. Please try again.' })
    }
  }, [])

  const leave = useCallback((expired: boolean) => {
    clearData()
    setState((now) => ('config' in now ? { at: 'signed-out', config: now.config, expired } : now))
  }, [])

  useEffect(() => {
    setSignedOutHandler(() => leave(true))
    void start()
  }, [start, leave])

  if (state.at === 'starting')
    return (
      <div className="wrap band">
        <Loading what="your portal" />
      </div>
    )
  if (state.at === 'failed')
    return (
      <div className="wrap band">
        <LoadError message={state.message} retry={start} />
      </div>
    )
  if (state.at === 'signed-out') return <SignIn config={state.config} expired={state.expired} onSignedIn={() => setState({ at: 'signed-in', config: state.config })} />
  return (
    <SignedIn
      config={state.config}
      onSignOut={() => {
        void auth.signOut()
        leave(false)
      }}
    />
  )
}

function SignedIn({ config, onSignOut }: { config: PortalConfig; onSignOut: () => void }) {
  const me = useData<Overview>('me')
  const navigate = useNavigate()
  const { pathname } = useLocation()
  const [message, setMessage] = useState('')
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined)
  const toast = useCallback((text: string) => {
    setMessage(text)
    clearTimeout(timer.current)
    timer.current = setTimeout(() => setMessage(''), 3500)
  }, [])

  const screen = pathname.split('/')[1]
  useEffect(() => {
    // braces: newer browsers return a promise here, which React would take for a clean-up
    window.scrollTo(0, 0)
  }, [screen])

  const signOut = () => {
    navigate('/', { replace: true })
    onSignOut()
  }

  const links = NAV.map(([to, label]) => (
    <NavLink key={to} to={to} end={to === '/'}>
      {label}
    </NavLink>
  ))
  const name = me.data?.policy.name ?? ''

  return (
    <>
      <header className="top noprint">
        <div className="wrap">
          <NavLink className="brand" to="/">
            <BrandMark />
            <span>{config.brandName}</span>
          </NavLink>
          <nav className="main" aria-label="Main">
            {links}
          </nav>
          <div className="who">
            <span className="avatar" aria-hidden="true">
              {initials(name)}
            </span>
            <span className="nm">{name}</span>
            <button className="btn ghost sm" onClick={signOut}>
              Sign out
            </button>
          </div>
        </div>
      </header>
      <main>
        {me.data ? (
          <PortalContext value={{ config, me: me.data, toast, signOut }}>
            <Routes>
              <Route path="/" element={<Home />} />
              <Route path="/plan" element={<Plan />} />
              <Route path="/family" element={<Family />} />
              <Route path="/claims/:claimNo?" element={<Claims />} />
              <Route path="/letters/:reference?" element={<Letters />} />
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </PortalContext>
        ) : (
          <div className="wrap band">{me.error ? <LoadError message={me.error} retry={me.reload} /> : <Loading what="your cover" />}</div>
        )}
      </main>
      <nav className="tabs noprint" aria-label="Main">
        {links}
      </nav>
      <div className={message ? 'toast noprint' : 'toast noprint empty'} role="status">
        {message}
      </div>
    </>
  )
}
