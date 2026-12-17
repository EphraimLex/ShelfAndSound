import { useEffect, useState } from 'react'

export default function LibraryManagement({ onBookAdded, onAccessChecked }) {
   const [access, setAccess] = useState('checking')
   const [accessAttempt, setAccessAttempt] = useState(0)
   const [source, setSource] = useState('file')
   const [saving, setSaving] = useState(false)
   const [error, setError] = useState('')
   const [notice, setNotice] = useState('')

   useEffect(() => {
      const controller = new AbortController()

      async function checkAccess() {
         try {
            const response = await fetch('/api/librarian/access', {
               signal: controller.signal,
               cache: 'no-store',
            })

            if (controller.signal.aborted) return

            if (response.status === 200) {
               setAccess('allowed')
               onAccessChecked?.('librarian')
            } else if (response.status === 403) {
               setAccess('denied')
               onAccessChecked?.('member')
            } else if (response.status === 401) {
               setAccess('denied')
               onAccessChecked?.(null)
            } else {
               setAccess('error')
               onAccessChecked?.(null)
            }
         } catch {
            if (controller.signal.aborted) return
            setAccess('error')
            onAccessChecked?.(null)
         }
      }

      checkAccess()
      return () => controller.abort()
   }, [accessAttempt, onAccessChecked])

   function clearForm(form) {
      // Clear only the book inputs, leaving the selected source unchanged.
      for (const name of ['title', 'author', 'authorSortName', 'edition', 'publisher', 'publicationYear', 'file', 'sourceUrl']) {
         const input = form.elements.namedItem(name)
         if (input) input.value = ''
      }
      setError('')
      setNotice('')
   }

   // Enter advances text fields. Keep native keys for the source menu,
   // file picker and buttons, and leave Tab and Shift+Tab unchanged.
   function handleBookKeyDown(event) {
      if (event.key !== 'Enter' || event.nativeEvent.isComposing ||
          event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return

      const field = event.target
      if (!field.matches('input[type="number"], input[type="url"], input:not([type]), input[type="text"]')) return

      event.preventDefault()
      if (event.repeat) return

      const fields = Array.from(event.currentTarget.querySelectorAll(
         'input:enabled, select:enabled, button[type="submit"]:enabled'
      ))
      const index = fields.indexOf(field)
      if (index >= 0) fields[index + 1]?.focus()
   }

   async function registerBook(event) {
      event.preventDefault()
      if (saving) return

      const form = event.currentTarget
      const data = new FormData(form)
      for (const field of ['title', 'author', 'authorSortName', 'edition', 'publisher', 'publicationYear', 'sourceUrl']) {
         if (data.has(field)) data.set(field, data.get(field).trim())
      }

      setError('')
      setNotice('')

      function showError(field, message) {
         setError(message)
         form.elements.namedItem(field).focus()
      }

      if (!data.get('title')) return showError('title', 'Enter the book title.')
      if (!data.get('author')) return showError('author', 'Enter the author’s name.')

      const year = data.get('publicationYear')
      if (form.elements.namedItem('publicationYear').validity.badInput ||
          (year && (!/^\d{1,4}$/.test(year) || Number(year) < 1))) {
         return showError('publicationYear', 'Enter a whole year from 1 to 9999 or leave it blank.')
      }
      if (!year) data.delete('publicationYear')

      if (source === 'file') {
         const file = data.get('file')
         if (!file?.name) return showError('file', 'Choose an EPUB file.')
         if (!/\.epub$/i.test(file.name) || !file.size) {
            return showError('file', 'Choose a non-empty .epub file.')
         }
      } else {
         const link = data.get('sourceUrl')
         if (!link) return showError('sourceUrl', 'Enter the EPUB download link.')
         let url
         try {
            url = new URL(link)
         } catch {
            return showError('sourceUrl', 'Enter a valid EPUB download link.')
         }
         if (url.protocol !== 'https:' || url.hostname !== 'standardebooks.org' ||
             url.port || url.username || url.password || !/\.epub$/i.test(url.pathname)) {
            return showError('sourceUrl', 'Use a direct HTTPS .epub link from standardebooks.org.')
         }
      }

      setSaving(true)
      try {
         const response = await fetch('/api/books', {
            method: 'POST',
            body: data,
         })
         const result = await response.json().catch(() => null)

         if (!response.ok) {
            if (response.status === 401) {
               throw new Error('Your session has expired. Please sign in again.')
            }
            if (response.status === 403) {
               throw new Error('A librarian account is required to register books.')
            }
            const validationError = Object.values(result?.errors ?? {}).flat()[0]
            throw new Error(
               result?.message || validationError ||
               `Could not register the book (HTTP ${response.status}).`
            )
         }

         const title = result?.title || data.get('title')
         clearForm(form)
         setNotice(`Added “${title}” to the catalogue.`)
         onBookAdded(title)
      } catch (error) {
         setError(error instanceof TypeError
            ? 'Could not confirm the registration. Check the catalogue before trying again.'
            : error.message)
      } finally {
         setSaving(false)
      }
   }

   if (access === 'checking' || access === 'denied') return null

   if (access === 'error') {
      return (
         <div className="my-3">
            <p role="alert">Could not check library management access.</p>
            <button
               type="button"
               className="btn btn-outline-secondary"
               onClick={() => {
                  setAccess('checking')
                  setAccessAttempt(value => value + 1)
               }}
            >
               Retry
            </button>
         </div>
      )
   }

   return (
      <section className="my-4" aria-labelledby="management-heading">
         <h2 id="management-heading">Manage library</h2>

         <form onSubmit={registerBook} onKeyDown={handleBookKeyDown} noValidate>
            <fieldset disabled={saving}>
               <legend className="h5">Register a book</legend>

               <div className="row g-3 mb-3">
                  <div className="col-12 col-md-6">
                     <label htmlFor="book-title" className="form-label">Title</label>
                     <input id="book-title" name="title" className="form-control" required />
                  </div>
                  <div className="col-12 col-md-6">
                     <label htmlFor="book-author" className="form-label">Author</label>
                     <input id="book-author" name="author" className="form-control" required />
                  </div>
                  <div className="col-12 col-md-6">
                     <label htmlFor="book-author-sort" className="form-label">
                        Author sort name (optional)
                     </label>
                     <input
                        id="book-author-sort"
                        name="authorSortName"
                        className="form-control"
                     />
                  </div>
                  <div className="col-12 col-md-6">
                     <label htmlFor="book-edition" className="form-label">Edition (optional)</label>
                     <input id="book-edition" name="edition" className="form-control" />
                  </div>
                  <div className="col-12 col-md-6">
                     <label htmlFor="book-publisher" className="form-label">Publisher (optional)</label>
                     <input id="book-publisher" name="publisher" maxLength={256} className="form-control" />
                  </div>
                  <div className="col-12 col-md-6">
                     <label htmlFor="book-year" className="form-label">Publication year (optional)</label>
                     <input id="book-year" name="publicationYear" type="number" min="1" max="9999"
                        step="1" inputMode="numeric" className="form-control" style={{ maxWidth: '12rem' }} />
                  </div>
                  <div className="col-12 col-md-6">
                     <label htmlFor="book-source" className="form-label">Book source</label>
                     <select
                        id="book-source"
                        className="form-select"
                        value={source}
                        onChange={event => {
                           setSource(event.target.value)
                           setError('')
                           setNotice('')
                        }}
                     >
                        <option value="file">Upload an EPUB file</option>
                        <option value="link">Import from a download link</option>
                     </select>
                  </div>
                  <div className="col-12 col-md-6">
                     {source === 'file' ? (
                        <div key="file">
                           <label htmlFor="book-file" className="form-label">EPUB file</label>
                           <input
                              id="book-file"
                              name="file"
                              type="file"
                              accept=".epub,application/epub+zip"
                              className="form-control"
                              required
                           />
                        </div>
                     ) : (
                        <div key="link">
                           <label htmlFor="book-url" className="form-label">EPUB download link</label>
                           <input
                              id="book-url"
                              name="sourceUrl"
                              type="url"
                              aria-describedby="book-url-help"
                              className="form-control"
                              required
                           />
                           <div id="book-url-help" className="form-text">
                              Paste a direct HTTPS link to an .epub file on standardebooks.org.
                           </div>
                        </div>
                     )}
                  </div>
               </div>

               <div className="d-flex flex-wrap gap-2">
                  <button type="submit" className="btn btn-primary">
                     {saving ? 'Registering…' : 'Register book'}
                  </button>
                  <button
                     type="button"
                     className="btn btn-outline-secondary"
                     onClick={event => {
                        const form = event.currentTarget.form
                        clearForm(form)
                        form.elements.namedItem('title').focus()
                     }}
                  >
                     Clear form
                  </button>
               </div>
            </fieldset>

            <div role="status" aria-atomic="true">
               {saving && (
                  <div className="d-flex align-items-center gap-2 mt-3">
                     <span className="spinner-border spinner-border-sm flex-shrink-0" aria-hidden="true" />
                     <span>
                        Please wait while we register your book. Large or illustrated books can take a few minutes.
                        Please keep this page open.
                     </span>
                  </div>
               )}
            </div>

            {error && <p role="alert" className="text-danger mt-2">{error}</p>}
            {notice && <p role="status" className="text-success mt-2">{notice}</p>}
         </form>
      </section>
   )
}
