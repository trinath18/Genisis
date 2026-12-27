import '@fontsource-variable/inter/index.css'
import '@fontsource-variable/space-grotesk/index.css'
import { Component, StrictMode, type ReactNode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { App } from './App'
import { watchBackButton } from './platform'
import './styles.css'

/** A mistake in a screen shows a way out instead of an empty page. */
class Guard extends Component<{ children: ReactNode }, { failed: boolean }> {
  override state = { failed: false }
  static getDerivedStateFromError = () => ({ failed: true })
  override render() {
    if (!this.state.failed) return this.props.children
    return (
      <div className="wrap band" role="alert">
        <h1>Something went wrong</h1>
        <p>Your cover, claims and requests are not affected.</p>
        <button className="btn" onClick={() => window.location.assign('/')}>
          Start again
        </button>
      </div>
    )
  }
}

void watchBackButton()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <Guard>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </Guard>
  </StrictMode>,
)
