import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

type Reply = [status: number, body?: unknown]

/** A server that answers from a table and remembers what it was asked. */
function serve(answer: (path: string, headers: Headers) => Reply | Promise<Reply>) {
  const calls: string[] = []
  vi.stubGlobal('fetch', async (url: string, init: RequestInit) => {
    const path = url.replace('/api/', '')
    calls.push(path)
    const [status, body] = await answer(path, init.headers as Headers)
    return new Response(status === 204 ? null : JSON.stringify(body ?? {}), { status })
  })
  return calls
}

describe('api', () => {
  let module: typeof import('./api')
  beforeEach(async () => {
    vi.resetModules()
    module = await import('./api')
  })
  afterEach(() => vi.unstubAllGlobals())

  it('refreshes once for several calls that expire together, then repeats them', async () => {
    const calls = serve((path, headers) => (path === 'auth/refresh' ? [200, { accessToken: 'new', refreshToken: null }] : headers.get('Authorization') === 'Bearer new' ? [200, { path }] : [401]))
    expect(await Promise.all([module.api.get('me'), module.api.get('claims')])).toEqual([{ path: 'me' }, { path: 'claims' }])
    expect(calls.filter((path) => path === 'auth/refresh')).toHaveLength(1)
  })

  it('signs out when the session is over', async () => {
    serve(() => [401])
    const out = vi.fn()
    module.setSignedOutHandler(out)
    await expect(module.api.get('me')).rejects.toMatchObject({ status: 401 })
    expect(out).toHaveBeenCalledOnce()
  })

  it('does not sign out when the server cannot be reached', async () => {
    vi.stubGlobal('fetch', () => Promise.reject(new TypeError('offline')))
    const out = vi.fn()
    module.setSignedOutHandler(out)
    await expect(module.api.get('me')).rejects.toMatchObject({ status: 0 })
    expect(out).not.toHaveBeenCalled()
  })

  it('gives the message of each wrong field', async () => {
    serve(() => [400, { errors: { reason: ['Add a short reason.'] } }])
    await expect(module.api.post('letters', {})).rejects.toMatchObject({ status: 400, message: 'Add a short reason.', fields: { reason: 'Add a short reason.' } })
  })

  it('says who is calling, so the server can choose cookie or token', async () => {
    let client: string | null = null
    serve((_, headers) => {
      client = headers.get('X-Client')
      return [200, {}]
    })
    await module.api.get('me')
    expect(client).toBe('web')
  })
})
