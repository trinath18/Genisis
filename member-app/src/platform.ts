import { Capacitor } from '@capacitor/core'

/**
 * Everything that differs between the browser and the phone app is in this file. The rest of the source does not know which one it runs in.
 * The phone plugins are loaded only on a phone.
 */
export const isNative = Capacitor.isNativePlatform()

/** The server: the page's own on the web, the one set at build time in the phone app. */
export const apiBase = (import.meta.env.VITE_API_URL ?? '').replace(/\/+$/, '')

const TOKEN_KEY = 'refresh-token'

/** The phone app's refresh token, in the iOS Keychain or behind the Android Keystore. A browser keeps its own in a cookie that scripts cannot read. */
export const refreshTokenStore = {
  async get(): Promise<string | null> {
    if (!isNative) return null
    const { SecureStorage } = await import('@aparajita/capacitor-secure-storage')
    const value = await SecureStorage.get(TOKEN_KEY)
    return typeof value === 'string' ? value : null
  },
  async set(token: string): Promise<void> {
    if (!isNative) return
    const { KeychainAccess, SecureStorage } = await import('@aparajita/capacitor-secure-storage')
    await SecureStorage.set(TOKEN_KEY, token, false, false, KeychainAccess.whenUnlockedThisDeviceOnly)
  },
  async clear(): Promise<void> {
    if (!isNative) return
    const { SecureStorage } = await import('@aparajita/capacitor-secure-storage')
    await SecureStorage.remove(TOKEN_KEY)
  },
}

const toBase64 = (blob: Blob) =>
  new Promise<string>((resolve, reject) => {
    const reader = new FileReader()
    reader.onload = () => resolve(String(reader.result).split(',')[1] ?? '')
    reader.onerror = () => reject(reader.error)
    reader.readAsDataURL(blob)
  })

/** Gives the member a file: a download in the browser, the share sheet on a phone (where it can be saved, sent or printed). */
export async function saveFile(blob: Blob, name: string): Promise<void> {
  if (isNative) {
    const [{ Directory, Filesystem }, { Share }] = await Promise.all([import('@capacitor/filesystem'), import('@capacitor/share')])
    const { uri } = await Filesystem.writeFile({ path: name, data: await toBase64(blob), directory: Directory.Cache })
    try {
      await Share.share({ title: name, files: [uri] })
    } catch {
      // closing the share sheet is not an error
    }
    return
  }
  const url = URL.createObjectURL(blob)
  const link = Object.assign(document.createElement('a'), { href: url, download: name })
  document.body.append(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
}

export async function copyText(text: string): Promise<void> {
  if (isNative) {
    const { Clipboard } = await import('@capacitor/clipboard')
    await Clipboard.write({ string: text })
  } else {
    await navigator.clipboard.writeText(text)
  }
}

/** Android's back button: closes what is open, then leaves the app. */
export async function watchBackButton(): Promise<void> {
  if (!isNative) return
  const { App } = await import('@capacitor/app')
  await App.addListener('backButton', ({ canGoBack }) => (canGoBack ? window.history.back() : void App.exitApp()))
}
