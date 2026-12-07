import { useEffect, useState } from 'react'

export default function ReaderAccount() {
  const [mode, setMode] = useState('login')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [reader, setReader] = useState(null)
  const [busy, setBusy] = useState(true)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')

  const registering = mode === 'register'

  // Check whether the browser already has a valid sign-in cookie.
  useEffect(() => {
    const controller = new AbortController()

    async function checkSession() {
      try {
        const response = await fetch('/api/auth/manage/info', {
          signal: controller.signal,
        })

        if (response.status === 401) return
        if (!response.ok) throw new Error()

        setReader(await response.json())
      } catch {
        if (!controller.signal.aborted) {
          setError('Could not check your sign-in status. Is the API running?')
        }
      } finally {
        if (!controller.signal.aborted) setBusy(false)
      }
    }

    checkSession()
    return () => controller.abort()
  }, [])

  async function handleSubmit(event) {
    event.preventDefault()
    setBusy(true)
    setMessage('')
    setError('')

    try {
      const url = registering
        ? '/api/auth/register'
        : '/api/auth/login?useCookies=true'

      const response = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: email.trim(), password }),
      })

      if (!response.ok) {
        const problem = await response.json().catch(() => null)
        const validationMessages = Object.values(problem?.errors ?? {}).flat()

        if (validationMessages.length > 0) {
          if (registering) {
            setEmail('')
            setPassword('')
          }

          throw new Error(validationMessages.join(' '))
        }

        if (!registering && response.status === 401) {
          setEmail('')
          setPassword('')
          throw new Error('Sign-in failed. Check your email and password.')
        }

        throw new Error(`The request failed (HTTP ${response.status}).`)
      }

      setPassword('')

      if (registering) {
        setMode('login')
        setMessage('Account created. Sign in with your new password.')
        return
      }

      // Use the new sign-in cookie to retrieve the reader's email.
      const info = await fetch('/api/auth/manage/info')

      if (!info.ok) {
        throw new Error('Sign-in succeeded, but the account check failed.')
      }

      setReader(await info.json())
    } catch (error) {
      setError(
        error instanceof TypeError
          ? 'Could not reach the API. Check that it is running.'
          : error.message
      )
    } finally {
      setBusy(false)
    }
  }

  function switchMode() {
    setMode(registering ? 'login' : 'register')
    setPassword('')
    setMessage('')
    setError('')
  }

  return (
    <section className="mt-4" aria-labelledby="account-heading">
      <h2 id="account-heading" className="h4">Reader account</h2>

      {reader ? (
        <p>Signed in as <strong>{reader.email}</strong>.</p>
      ) : (
        <form onSubmit={handleSubmit}>
          <div className="mb-2">
            <label className="form-label" htmlFor="reader-email">
              Email
            </label>
            <input
              id="reader-email"
              className="form-control"
              type="email"
              autoComplete="email"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              required
            />
          </div>

          <div className="mb-3">
            <label className="form-label" htmlFor="reader-password">
              Password
            </label>
            <input
              id="reader-password"
              className="form-control"
              type="password"
              autoComplete={registering ? 'new-password' : 'current-password'}
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              required
            />
          </div>

          <button className="btn btn-primary" type="submit" disabled={busy}>
            {registering ? 'Register' : 'Sign in'}
          </button>

          <button
            className="btn btn-link"
            type="button"
            onClick={switchMode}
            disabled={busy}
          >
            {registering ? 'Use an existing account' : 'Create an account'}
          </button>
        </form>
      )}

      {message && <p className="mt-2" role="status">{message}</p>}
      {error && <p className="mt-2 text-danger" role="alert">{error}</p>}
    </section>
  )
}