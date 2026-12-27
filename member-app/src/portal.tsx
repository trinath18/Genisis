import { createContext, useContext } from 'react'
import type { Overview, PortalConfig } from './types'

/** What every signed-in screen needs. */
export interface Portal {
  config: PortalConfig
  me: Overview
  toast: (text: string) => void
  signOut: () => void
}

export const PortalContext = createContext<Portal | null>(null)

export const usePortal = () => {
  const portal = useContext(PortalContext)
  if (!portal) throw new Error('usePortal is used outside a signed-in screen')
  return portal
}
