import { useCallback, useEffect, useSyncExternalStore } from 'react'
import { api, ApiError } from './api'

/** What has been read, by path. A screen shows what is here at once and reads it again behind the scenes. Emptied on sign-out. */
interface Entry {
  data?: unknown
  error?: string
  loading: boolean
  /** Counts the reads, so an old answer never replaces a newer one. */
  turn: number
}

const cache = new Map<string, Entry>()
const listeners = new Set<() => void>()
const IDLE: Entry = { loading: true, turn: 0 }

const put = (path: string, entry: Entry) => {
  cache.set(path, entry)
  listeners.forEach((listener) => listener())
}

const subscribe = (listener: () => void) => {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export async function reload(path: string): Promise<void> {
  const before = cache.get(path) ?? IDLE
  const turn = before.turn + 1
  put(path, { ...before, loading: true, turn })
  const current = () => cache.get(path)?.turn === turn
  try {
    const data = await api.get(path)
    if (current()) put(path, { data, loading: false, turn })
  } catch (error) {
    if (current()) put(path, { ...before, loading: false, turn, error: error instanceof ApiError ? error.message : 'Something went wrong. Please try again.' })
  }
}

/** Forgets everything of the member who signed out. An answer still on its way is dropped, as its entry is gone. */
export const clearData = () => {
  cache.clear()
  listeners.forEach((listener) => listener())
}

export function useData<T>(path: string) {
  const entry = useSyncExternalStore(subscribe, () => cache.get(path) ?? IDLE)
  useEffect(() => {
    if (!cache.get(path)?.loading) void reload(path)
  }, [path])
  return { data: entry.data as T | undefined, error: entry.error, loading: entry.loading, reload: useCallback(() => reload(path), [path]) }
}
