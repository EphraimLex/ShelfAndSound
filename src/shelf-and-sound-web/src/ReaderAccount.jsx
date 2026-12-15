import { useEffect, useState } from 'react'

// Identity can return a general message or validation errors grouped by field.
async function getErrorMessage(response, fallback) {
   const problem = await response.json().catch(() => null)
   const messages = Object.values(problem?.errors ?? {}).flat()

   if (messages.length > 0) {
      return messages.join(' ')
   }

   return problem?.message || problem?.detail || fallback
}

export default function ReaderAccount({
   reader,
   setReader,
   accountHeading = 'Reader account',
}) {
   const [checkingSession, setCheckingSession] = useState(true)
   const [busy, setBusy] = useState(false)
   const [error, setError] = useState('')
   const [notice, setNotice] = useState('')

   const [signInEmail, setSignInEmail] = useState('')
   const [signInPassword, setSignInPassword] = useState('')
   const [showSignInPassword, setShowSignInPassword] = useState(false)

   const [registerEmail, setRegisterEmail] = useState('')
   const [registerPassword, setRegisterPassword] = useState('')
   const [showRegisterPassword, setShowRegisterPassword] = useState(false)
   

   // After a page refresh, ask Identity which account owns the sign-in cookie.
   // App checks the librarian role separately and supplies the account heading.
   useEffect(() => {
      const controller = new AbortController()

      async function restoreSession() {
         try {
            const response = await fetch('/api/auth/manage/info', {
               credentials: 'same-origin',
               cache: 'no-store',
               signal: controller.signal,
            })

            if (response.status === 401) {
               if (!controller.signal.aborted) setReader(null)
               return
            }

            if (!response.ok) {
               throw new Error('Could not check your sign-in session.')
            }

            const account = await response.json()

            if (!controller.signal.aborted) {
               setReader({ email: account.email })
            }
         } catch (error) {
            if (!controller.signal.aborted) {
               setError(error instanceof TypeError
                  ? 'Could not reach the server to check your sign-in session.'
                  : error.message)
            }
         } finally {
            if (!controller.signal.aborted) setCheckingSession(false)
         }
      }

      restoreSession()
      return () => controller.abort()
   }, [setReader])

   function validateAccount(form) {
      setNotice('')
      setError('')

      const email = form.elements.namedItem("email")
      const password = form.elements.namedItem("password")

      if (!email.value.trim()) {
         setError('Please enter your email address.')
         email.focus()
         return false
      }

      if (email.validity.typeMismatch) {
         setError('Please enter a valid email address.')
         email.focus()
         return false
      }

      if (!password.value) {
         setError('Please enter your password.')
         password.focus()
         return false
      }

      return true
   }

   async function signIn(event) {
      event.preventDefault()
      if (busy) return

      if (!validateAccount(event.currentTarget)) return

      setBusy(true)

      const email = signInEmail.trim()

      try {
         // useCookies=true tells Identity to create the browser sign-in cookie.
         const response = await fetch('/api/auth/login?useCookies=true', {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ email, password: signInPassword }),
         })

         if (!response.ok) {
            if (response.status === 401) {
               throw new Error('Sign-in failed. Check your email and password.')
            }

            throw new Error(await getErrorMessage(response, 'Could not sign in.'))
         }

         setSignInEmail('')
         setRegisterEmail('')
         setRegisterPassword('')
         setShowRegisterPassword(false)

         // This update prompts App to check the role for the new session.
         setReader({ email })
      } catch (error) {
         setError(error instanceof TypeError
            ? 'Could not reach the server. Please try signing in again.'
            : error.message)
      } finally {
         setSignInPassword('')
         setShowSignInPassword(false)
         setBusy(false)
      }
   }

   async function register(event) {
      event.preventDefault()
      if (busy) return

      if (!validateAccount(event.currentTarget)) return

      setBusy(true)

      try {
         const response = await fetch('/api/auth/register', {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
               email: registerEmail.trim(),
               password: registerPassword,
            }),
         })

         if (!response.ok) {
            throw new Error(await getErrorMessage(
               response,
               'Could not create your account. Please check your details.'
            ))
         }

         // Registration creates the member account. Sign-in starts the session.
         setRegisterEmail('')
         setNotice('Your member account has been created. You can now sign in.')
      } catch (error) {
         setError(error instanceof TypeError
            ? 'Could not confirm registration. Try signing in before registering again.'
            : error.message)
      } finally {
         setRegisterPassword('')
         setShowRegisterPassword(false)
         setBusy(false)
      }
   }

   async function signOut() {
      if (busy) return

      setBusy(true)
      setError('')
      setNotice('')

      try {
         // The project's logout endpoint expects an empty JSON object.
         const response = await fetch('/api/auth/logout', {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({}),
         })

         // A 401 means the browser session has already expired.
         if (!response.ok && response.status !== 401) {
            throw new Error(await getErrorMessage(response, 'Could not sign out.'))
         }

         setReader(null)
         setNotice('You have signed out.')
      } catch (error) {
         setError(error instanceof TypeError
            ? 'Could not confirm sign-out. Please try again.'
            : error.message)
      } finally {
         setBusy(false)
      }
   }

   return (
      <section aria-labelledby="account-heading" className="my-4">
         <h2 id="account-heading">
            {checkingSession ? 'Account' : accountHeading}
         </h2>

         {error && <p role="alert" className="text-danger">{error}</p>}
         {notice && <p role="status">{notice}</p>}

         {checkingSession ? (
            <p role="status">Checking your sign-in session…</p>
         ) : reader ? (
            <div>
               <p>
                  Signed in as <strong>{reader.email}</strong>.
               </p>

               <button
                  type="button"
                  className="btn btn-outline-secondary"
                  disabled={busy}
                  onClick={signOut}
               >
                  {busy ? 'Signing out…' : 'Sign out'}
               </button>
            </div>
         ) : (
            <div className="row g-4">
               <div className="col-md-6">
                  <form onSubmit={signIn} noValidate>
                     <fieldset disabled={busy}>
                        <legend className="h5">Sign in</legend>

                        <label htmlFor="sign-in-email" className="form-label">
                           Email
                        </label>
                        <input
                           id="sign-in-email"
                           name="email"
                           type="email"
                           autoComplete="section-login username"
                           className="form-control mb-3"
                           required
                           value={signInEmail}
                           onChange={event => setSignInEmail(event.target.value)}
                        />

                        <label htmlFor="sign-in-password" className="form-label">
                           Password
                        </label>
                        <div className="input-group mb-3">
                           <input
                              id="sign-in-password"
                              name="password"
                              type={showSignInPassword ? 'text' : 'password'}
                              autoComplete="section-login current-password"
                              className="form-control"
                              required
                              value={signInPassword}
                              onChange={event => setSignInPassword(event.target.value)}
                           />

                           <button
                              type="button"
                              className="btn btn-outline-secondary"
                              aria-controls="sign-in-password"
                              onClick={() => setShowSignInPassword(value => !value)}
                           >
                              {showSignInPassword ? 'Hide password' : 'Show password'}
                           </button>
                        </div>

                        <button type="submit" className="btn btn-primary">
                           Sign in
                        </button>
                     </fieldset>
                  </form>
               </div>

               <div className="col-md-6">
                  <form onSubmit={register} noValidate>
                     <fieldset disabled={busy}>
                        <legend className="h5">Become a member</legend>

                        <label htmlFor="register-email" className="form-label">
                           Email
                        </label>
                        <input
                           id="register-email"
                           name="email"
                           type="email"
                           autoComplete="section-register email"
                           className="form-control mb-3"
                           required
                           value={registerEmail}
                           onChange={event => setRegisterEmail(event.target.value)}
                        />

                        <label htmlFor="register-password" className="form-label">
                           Choose a password
                        </label>
                        <div className="input-group mb-3">
                           <input
                              id="register-password"
                              name="password"
                              type={showRegisterPassword ? 'text' : 'password'}
                              autoComplete="section-register new-password"
                              className="form-control"
                              required
                              value={registerPassword}
                              onChange={event => setRegisterPassword(event.target.value)}
                           />

                           <button
                              type="button"
                              className="btn btn-outline-secondary"
                              aria-controls="register-password"
                              onClick={() => setShowRegisterPassword(value => !value)}
                           >
                              {showRegisterPassword ? 'Hide password' : 'Show password'}
                           </button>
                        </div>

                        <button type="submit" className="btn btn-primary">
                           Create account
                        </button>
                     </fieldset>
                  </form>
               </div>
            </div>
         )}
      </section>
   )
}