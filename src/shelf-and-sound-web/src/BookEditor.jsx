import { useRef, useState } from 'react'

const fields = [
   ['title', 'Title'], ['author', 'Author'],
   ['authorSortName', 'Author sort name'], ['edition', 'Edition'],
   ['publisher', 'Publisher'], ['publicationYear', 'Publication year'],
]

async function request(url, options = {}) {
   const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store', ...options })
   const data = await response.json().catch(() => null)
   if (response.status === 401) throw new Error('Please sign in again.')
   if (response.status === 403) throw new Error('A librarian account is required.')
   if (!response.ok || !data?.id) {
      throw new Error(data?.message || Object.values(data?.errors ?? {}).flat().join(' ')
         || 'Could not confirm the book details. Refresh the catalogue and check the book.')
   }
   return data
}

export default function BookEditor({ book, onSaved }) {
   const saveButtonRef = useRef(null)
   const [details, setDetails] = useState(null)
   const [busy, setBusy] = useState(false)
   const [error, setError] = useState('')
   const [notice, setNotice] = useState('')
   const url = '/api/books/' + encodeURIComponent(book.id)

   async function edit() {
      setBusy(true)
      setNotice('')
      setError('')
      try {
         setDetails(await request(url + '/metadata'))
      } catch (e) {
         setError(e.message)
      } finally {
         setBusy(false)
      }
   }

   // Enter in the last field moves focus without submitting the form.
   // A separate Enter on the focused button uses normal form validation.
   function handleYearKeyDown(event) {
      if (event.key !== 'Enter' || event.nativeEvent.isComposing) return
      event.preventDefault()
      if (!event.repeat) saveButtonRef.current?.focus()
   }

   async function save(event) {
      event.preventDefault()
      if (busy) return
      const values = Object.fromEntries(new FormData(event.currentTarget))
      if (!values.title.trim() || !values.author.trim()) {
         setError('Enter both a title and an author.')
         return
      }
      values.publicationYear = values.publicationYear ? Number(values.publicationYear) : null
      setBusy(true)
      setError('')
      try {
         const updated = await request(url, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(values),
         })
         onSaved(updated)
         setDetails(null)
         setNotice('Changes saved.')
      } catch (e) {
         setError(e.message)
      } finally {
         setBusy(false)
      }
   }

   return (
      <div className={details || error || notice ? 'book-editor mt-2' : 'book-edit-action'}>
         {!details ? (
            <button type="button" className="btn btn-outline-primary btn-sm"
               disabled={busy} onClick={edit} aria-label={'Edit ' + book.title}>
               {busy ? 'Loading…' : 'Edit'}
            </button>
         ) : (
            <form onSubmit={save} className="text-start border rounded p-3">
               <fieldset disabled={busy}>
                  <legend className="h5">Edit book details</legend>
                  <div className="row g-3">
                     {fields.map(([name, label]) => (
                        <label key={name} className="col-12 col-md-6">
                           {label}
                           <input className="form-control mt-1" name={name}
                              onKeyDown={name === 'publicationYear' ? handleYearKeyDown : undefined}
                              required={name === 'title' || name === 'author'}
                              defaultValue={details[name] ?? ''}
                              type={name === 'publicationYear' ? 'number' : 'text'}
                              maxLength={name === 'publisher' ? 256 : undefined}
                              min={name === 'publicationYear' ? 1 : undefined}
                              max={name === 'publicationYear' ? 9999 : undefined} />
                        </label>
                     ))}
                  </div>
                  <div className="d-flex gap-2 mt-3 flex-wrap">
                     <button ref={saveButtonRef} className="btn btn-primary" type="submit"
                        onKeyDown={event => {
                           // Holding down the first Enter must not trigger a save.
                           if (event.key === 'Enter' && event.repeat) event.preventDefault()
                        }}>
                        {busy ? 'Saving…' : 'Save changes'}
                     </button>
                     <button type="button" className="btn btn-outline-secondary"
                        onClick={() => { setDetails(null); setError('') }}>Cancel</button>
                  </div>
               </fieldset>
            </form>
         )}
         {error && <p role="alert" className="mt-2 text-danger">{error}</p>}
         {notice && <p role="status" className="mt-2 text-success">{notice}</p>}
      </div>
   )
}
