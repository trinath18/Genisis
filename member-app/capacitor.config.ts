import type { CapacitorConfig } from '@capacitor/cli'

// Choose the id before `npx cap add android` or `ios`: it is the app's identity in the stores and cannot be changed after the first release.
const config: CapacitorConfig = {
  appId: 'com.example.memberportal',
  appName: 'Member Portal',
  webDir: 'dist',
}

export default config
