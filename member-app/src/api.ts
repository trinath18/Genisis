import { apiBase, isNative, refreshTokenStore } from './platform'

/** An answer that is not a success, or no answer at all (status 0). `fields` has the message for each wrong field. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly fields: Record<string, string> = {},
  ) {
    super(message)
  }
}

const OFFLINE = 'We can’t reach the server. Check your connection, then try again.'
const client = isNative ? 'app' : 'web'

let accessToken: string | null = null
let refreshing: Promise<boolean> | null = null
let onSignedOut: () => void = () => {}

/** Called when the server ends the session. */
export const setSignedOutHandler = (handler: () => void) => {
  onSignedOut = handler
}

async function send(path: string, init: RequestInit): Promise<Response> {
  const headers = new Headers(init.headers)
  headers.set('X-Client', client)
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`)
  try {
    // the phone app calls another origin and never uses cookies
    return await fetch(`${apiBase}/api/${path}`, { ...init, headers, credentials: isNative ? 'omit' : 'same-origin' })
  } catch {
    throw new ApiError(0, OFFLINE)
  }
}

async function toError(response: Response): Promise<ApiError> {
  const body = (await response.json().catch(() => null)) as { detail?: string; errors?: Record<string, string[]> } | null
  const fields = Object.fromEntries(Object.entries(body?.errors ?? {}).map(([name, messages]) => [name, messages[0] ?? '']))
  return new ApiError(response.status, body?.detail ?? Object.values(fields)[0] ?? 'Something went wrong. Please try again.', fields)
}

const json = (body: unknown): RequestInit => ({ method: 'POST', body: JSON.stringify(body), headers: { 'Content-Type': 'application/json' } })

interface Session {
  accessToken: string
  refreshToken: string | null
}

async function open(session: Session) {
  accessToken = session.accessToken
  if (session.refreshToken) await refreshTokenStore.set(session.refreshToken)
}

/** Gets a new access token. False when the session is over; throws when the server can't be reached, which does not sign anyone out. */
export function refresh(): Promise<boolean> {
  refreshing ??= (async () => {
    const refreshToken = await refreshTokenStore.get()
    if (isNative && !refreshToken) return false
    const response = await send('auth/refresh', json({ refreshToken }))
    if (response.status === 401) {
      accessToken = null
      await refreshTokenStore.clear()
      return false
    }
    if (!response.ok) throw await toError(response)
    await open((await response.json()) as Session)
    return true
  })().finally(() => {
    refreshing = null
  })
  return refreshing
}

async function call(path: string, init: RequestInit = {}): Promise<Response> {
  let response = await send(path, init)
  if (response.status === 401) {
    if (!(await refresh())) {
      onSignedOut()
      throw new ApiError(401, 'Please sign in again.')
    }
    response = await send(path, init)
  }
  if (!response.ok) throw await toError(response)
  return response
}

export const api = {
  get: async <T>(path: string) => (await (await call(path)).json()) as T,
  post: async <T>(path: string, body: unknown) => {
    const response = await call(path, json(body))
    return (response.status === 204 ? undefined : await response.json()) as T
  },
  upload: async (path: string, file: File) => {
    const form = new FormData()
    form.append('file', file)
    await call(path, { method: 'POST', body: form })
  },
  blob: async (path: string) => (await call(path)).blob(),
}

/** Without a session: a 401 here is a wrong code, not the end of one. */
async function anonymous<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await send(path, init ?? {})
  if (!response.ok) throw await toError(response)
  return (await response.json()) as T
}

export const auth = {
  config: <T>() => anonymous<T>('config'),
  start: (memberNo: string, dateOfBirth: string) => anonymous<{ challengeId: string; expiresInMinutes: number }>('auth/start', json({ memberNo, dateOfBirth: dateOfBirth || null })),
  verify: async (challengeId: string, code: string) => open(await anonymous<Session>('auth/verify', json({ challengeId, code }))),
  signOut: async () => {
    const refreshToken = await refreshTokenStore.get()
    accessToken = null
    await refreshTokenStore.clear()
    await send('auth/sign-out', json({ refreshToken })).catch(() => undefined)
  },
}
