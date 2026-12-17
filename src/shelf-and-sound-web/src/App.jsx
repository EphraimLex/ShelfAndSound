import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react'
import BookEditor from './BookEditor.jsx'
import ReaderAccount from './ReaderAccount.jsx'
import LibraryManagement from './LibraryManagement.jsx'

// Keep epub.js and its dependencies out of the initial catalogue download.
const LazyReader = lazy(() => import('./ReaderEntry.jsx').catch(() => ({
   default: ReaderLoadError,
})))

function ReaderLoadError({ onBack }) {
   return (
      <div role="alert" className="alert alert-warning">
         <p>The reader could not load. Check your connection and reload the page to try again.</p>
         <button type="button" className="btn btn-outline-secondary" onClick={onBack}>
            Back to My Loans
         </button>
      </div>
   )
}

// Display dates in the reader's local time zone.
const dateFormatter = new Intl.DateTimeFormat('en-GB', {
   day: 'numeric',
   month: 'long',
   year: 'numeric',
})

const noticeDateFormatter = new Intl.DateTimeFormat('en-GB', {
   dateStyle: 'long',
   timeStyle: 'short',
})

function App() {
   const [archiveVersion, setArchiveVersion] = useState(0)
   const [restoreVersion, setRestoreVersion] = useState(0)
   // ReaderAccount updates this when the browser session changes.
   const [reader, setReader] = useState(null)
   const [checkedAccount, setCheckedAccount] = useState(null)

   // Associate the access result with the account that was checked.
   const handleAccessChecked = useCallback(view => {
      setCheckedAccount({ reader, view })
   }, [reader])

   const accountView = reader && checkedAccount?.reader === reader
      ? checkedAccount.view
      : null

   const memberReader = accountView === 'member' ? reader : null

   let accountHeading = 'Reader account'
   if (accountView === 'librarian') {
      accountHeading = 'Librarian account'
   } else if (reader && accountView !== 'member') {
      accountHeading = 'Account'
   }

   const [term, setTerm] = useState('')
   const [browseBy, setBrowseBy] = useState('title')
   const [firstLetter, setFirstLetter] = useState('')
   const [books, setBooks] = useState([])
   const [showingAll, setShowingAll] = useState(false)
   const [searchLabel, setSearchLabel] = useState('')
   const [loading, setLoading] = useState(false)
   const [error, setError] = useState('')

   const activeRequest = useRef(null)

   useEffect(() => {
      return () => activeRequest.current?.abort()
   }, [])

   function clearSearch() {
      activeRequest.current?.abort()
      setTerm('')
      setFirstLetter('')
      setBooks([])
      setShowingAll(false)
      setSearchLabel('')
      setLoading(false)
      setError('')
   }

   async function searchBooks(parameters, label) {
      // Only the latest search should update the catalogue.
      activeRequest.current?.abort()

      const controller = new AbortController()
      activeRequest.current = controller

      setShowingAll(parameters === null)
      setSearchLabel(label)
      setBooks([])
      setLoading(true)
      setError('')

      try {
         const url = parameters === null
            ? '/api/books'
            : `/api/books/search?${new URLSearchParams(parameters)}`
         const response = await fetch(url, {
            cache: 'no-store',
            signal: controller.signal,
         })

         if (!response.ok) {
            throw new Error(`The API returned HTTP ${response.status}`)
         }

         const matches = await response.json()

         if (!controller.signal.aborted) {
            setBooks(matches)
         }
      } catch {
         if (!controller.signal.aborted) {
            setError('Could not search the catalogue. Please try again.')
         }
      } finally {
         if (!controller.signal.aborted) {
            setLoading(false)
         }
      }
   }

   function showAllBooks() {
      setTerm('')
      setFirstLetter('')
      setBrowseBy('title')
      return searchBooks(null, 'All books')
   }

   function submitTextSearch(event) {
      event.preventDefault()

      const text = term.trim()
      if (!text) {
         clearSearch()
         return
      }

      setFirstLetter('')
      searchBooks({ term: text }, `“${text}”`)
   }

   function submitLetterSearch(event) {
      event.preventDefault()

      const letter = firstLetter.toUpperCase()
      const label = browseBy === 'author'
         ? `author surnames beginning with ${letter}`
         : `titles beginning with ${letter}`

      setTerm('')
      setFirstLetter(letter)
      searchBooks({ by: browseBy, letter }, label)
   }

   // BookEditor calls this only after the API confirms the update.
   // Merge by ID to preserve the order of the current search results.
   function handleBookEdited(updated) {
      setBooks(current => current.map(book =>
         book.id === updated.id ? { ...book, ...updated } : book
      ))

      // Clear any archive search that still shows the old book details.
      setRestoreVersion(value => value + 1)
   }

   function showRegisteredBook(title) {
      setTerm(title)
      setFirstLetter('')
      searchBooks({ term: title }, `“${title}”`)
   }

   return (
      <main className="container py-4">
         <header className="library-header">
            <h1>Shelf &amp; Sound</h1>
            <p>Your digital library for borrowing and reading e-books.</p>
         </header>

         {reader && (
            <LibraryManagement
               key={`library-management-${reader.email}`}
               onAccessChecked={handleAccessChecked}
               onBookAdded={showRegisteredBook}
            />
         )}

         {accountView === 'librarian' && (
            <section className="my-4" aria-labelledby="admin-heading">
               <h2 id="admin-heading">Library administration</h2>
               <div className="d-flex flex-wrap gap-2">
                  <LibrarianLoans key={reader.email} />
                  <RemovedBooks key={'removed:' + reader.email + ':' + archiveVersion} onRestored={() => {
                     setRestoreVersion(value => value + 1)
                     showAllBooks()
                  }} />
                  <CatalogueRemoval key={'remove:' + reader.email + ':' + restoreVersion} onArchived={id => {
                     setArchiveVersion(value => value + 1)
                     setBooks(current => current.filter(book => book.id !== id))
                  }} />
               </div>
            </section>
         )}

         <section aria-labelledby="catalogue-heading" className="my-4">
            <h2 id="catalogue-heading">Catalogue</h2>

            <form onSubmit={submitTextSearch} role="search">
               <label htmlFor="catalogue-search" className="form-label">
                  Search by title or author
               </label>

               <div className="input-group">
                  <input
                     id="catalogue-search"
                     type="search"
                     className="form-control"
                     value={term}
                     onChange={event => {
                        const value = event.target.value
                        if (value === '') {
                           clearSearch()
                        } else {
                           setTerm(value)
                        }
                     }}
                  />

                  <button type="submit" className="btn btn-primary">
                     Search
                  </button>
                  <button type="button" className="btn btn-outline-primary" onClick={showAllBooks}>
                     Show all books
                  </button>
                  {(searchLabel || term || firstLetter) && (
                     <button type="button" className="btn btn-outline-primary" onClick={clearSearch}>
                        Clear
                     </button>
                  )}
               </div>
            </form>

            <form onSubmit={submitLetterSearch} className="mt-4">
               <fieldset>
                  <legend className="h5">Browse by first letter</legend>

                  <div className="d-flex flex-wrap align-items-end gap-3">
                     <div>
                        <label htmlFor="browse-by" className="form-label">
                           Browse by
                        </label>

                        <select
                           id="browse-by"
                           className="form-select"
                           value={browseBy}
                           onChange={event => setBrowseBy(event.target.value)}
                        >
                           <option value="title">Title</option>
                           <option value="author">Author surname</option>
                        </select>
                     </div>

                     <div>
                        <label htmlFor="first-letter" className="form-label">
                           First letter
                        </label>

                        <input
                           id="first-letter"
                           type="text"
                           className="form-control"
                           style={{ width: '6rem' }}
                           maxLength={1}
                           pattern="[A-Za-zÅÄÖåäö]"
                           title="Enter one letter from A–Z, Å, Ä or Ö."
                           placeholder="e.g. L"
                           required
                           value={firstLetter}
                           onChange={event => {
                              const value = event.target.value
                              if (value === '') {
                                 clearSearch()
                              } else {
                                 setFirstLetter(value)
                              }
                           }}
                        />
                     </div>

                     <button type="submit" className="btn btn-primary">
                        Browse
                     </button>
                  </div>
               </fieldset>
            </form>

            <div role="status" className="mt-3">
               {loading && <p>{showingAll ? 'Loading all books…' : 'Searching…'}</p>}
               {searchLabel && !loading && !error && (
                  <span className={books.length ? 'visually-hidden' : undefined}>
                     {books.length
                        ? `Available books (${books.length})`
                        : showingAll ? 'No books available.' : `No books found for ${searchLabel}.`}
                  </span>
               )}
            </div>

            {error && <p role="alert">{error}</p>}
         </section>

         {/* Only a verified librarian receives the edit callback.
             The API also checks the Librarian role on every edit request. */}
         <CatalogueResultsAndLoans
            onEdited={accountView === 'librarian' ? handleBookEdited : null}
            key={memberReader?.email ?? 'catalogue-only'}
            books={books}
            isVisitor={!reader}
            filterLabel={showingAll ? null : searchLabel}
            reader={memberReader}
         />

         <ReaderAccount
            reader={reader}
            setReader={setReader}
            accountHeading={accountHeading}
         />
      </main>
   )
}

function LibrarianLoans() {
   const [open, setOpen] = useState(false)

   return (
      <>
         <button type="button" className="btn btn-primary"
            aria-expanded={open} aria-controls="borrowed-books"
            onClick={() => setOpen(value => !value)}>
            {open ? 'Hide borrowed books' : 'View borrowed books'}
         </button>
         <div id="borrowed-books" hidden={!open} className="order-last w-100">
            {open && <LibrarianLoanList />}
         </div>
      </>
   )
}

const loanDateFormatter = new Intl.DateTimeFormat('en-GB', {
   day: 'numeric', month: 'short', year: 'numeric',
})

function LibrarianLoanList() {
   const [loans, setLoans] = useState(null)
   const [error, setError] = useState('')
   const [refresh, setRefresh] = useState(0)

   useEffect(() => {
      const controller = new AbortController()

      async function loadLoans() {
         try {
            const response = await fetch('/api/librarian/loans', {
               cache: 'no-store',
               signal: controller.signal,
            })
            if (response.status === 401) throw new Error('Please sign in again.')
            if (response.status === 403) throw new Error('Librarian access is required.')
            if (!response.ok) throw new Error('Could not load active loans. Please try again.')

            const rows = await response.json()
            if (!Array.isArray(rows)) throw new Error('Unexpected loan list response.')
            if (!controller.signal.aborted) setLoans(rows)
         } catch (err) {
            if (!controller.signal.aborted) {
               setError(err instanceof TypeError || err instanceof SyntaxError
                  ? 'Could not load active loans. Please try again.'
                  : err.message)
            }
         }
      }

      loadLoans()
      return () => controller.abort()
   }, [refresh])

   const loading = loans === null && !error

   function refreshLoans() {
      setLoans(null)
      setError('')
      setRefresh(value => value + 1)
   }

   return (
      <section className="my-4" aria-labelledby="librarian-loans-heading">
         <div className="d-flex flex-wrap gap-2 justify-content-between align-items-center mb-3">
            <h2 id="librarian-loans-heading" className="mb-0">
               Active loans{loans !== null && ` (${loans.length})`}
            </h2>
            <button type="button" className="btn btn-outline-primary"
               disabled={loading} onClick={refreshLoans}>
               Refresh loans
            </button>
         </div>
         {loading && <p role="status">Loading active loans…</p>}
         {error && <p role="alert" className="text-danger">{error}</p>}
         {loans?.length === 0 && <p role="status">No books are currently on loan.</p>}
         {loans?.length > 0 && (
            <div className="loan-register">
               <style>{`
                  .loan-register {
                     container-type: inline-size;
                     text-align: left;
                     color: var(--bs-body-color, #202c38);
                     font-size: 1rem;
                     line-height: 1.45;
                     --rule: var(--bs-border-color, #dce2e8);
                     --quiet: var(--bs-secondary-color, #526170);
                     --tint: var(--bs-tertiary-bg, #f3f6fa);
                  }
                  .loan-register table {
                     width: 100%; border: 1px solid var(--rule);
                     border-radius: .75rem; border-spacing: 0;
                     border-collapse: separate; overflow: hidden;
                     color: inherit; text-align: left;
                  }
                  .loan-register :is(th, td) {
                     padding: .95rem .8rem; vertical-align: top; text-align: left;
                  }
                  .loan-register thead th {
                     background: var(--tint); font-size: .9rem; font-weight: 600;
                  }
                  .loan-register tbody :is(th, td) { border-top: 1px solid var(--rule); }
                  .loan-register tbody tr:hover { background: var(--tint); }
                  .loan-register tbody th { width: 34%; overflow-wrap: anywhere; }
                  .loan-register .byline {
                     display: block; margin-top: .2rem; font-size: .92rem;
                     color: var(--quiet); font-weight: 400;
                  }
                  .loan-register .email { overflow-wrap: anywhere; }
                  .loan-register time { white-space: nowrap; font-variant-numeric: tabular-nums; }
                  .loan-register .due { font-weight: 700; }
                  .loan-register .field-name { display: none; }
                  @container (max-width: 46rem) {
                     .loan-register table { display: block; border: 0; }
                     .loan-register thead {
                        position: absolute; width: 1px; height: 1px;
                        overflow: hidden; clip-path: inset(50%);
                     }
                     .loan-register tbody { display: grid; gap: .85rem; }
                     .loan-register tbody tr {
                        display: grid; grid-template-columns: repeat(2, minmax(0, 1fr));
                        border: 1px solid var(--rule); border-radius: .75rem; overflow: hidden;
                     }
                     .loan-register tbody th, .loan-register .email {
                        grid-column: 1 / -1; width: auto; border: 0;
                     }
                     .loan-register tbody th { background: var(--tint); }
                     .loan-register tbody :is(th, td) { padding: .75rem; }
                     .loan-register .field-name {
                        display: block; color: var(--quiet); font-size: .875rem;
                        font-weight: 400; margin-bottom: .15rem;
                     }
                  }
                  @container (max-width: 18rem) {
                     .loan-register tbody tr { grid-template-columns: minmax(0, 1fr); }
                     .loan-register time { white-space: normal; }
                  }
               `}</style>
               <p className="small text-body-secondary mb-2">Earliest due date first</p>
               <table role="table" aria-labelledby="librarian-loans-heading">
                  <thead role="rowgroup">
                     <tr role="row">
                        <th role="columnheader" scope="col">Book</th>
                        <th role="columnheader" scope="col">Borrower</th>
                        <th role="columnheader" scope="col">Borrowed</th>
                        <th role="columnheader" scope="col" aria-sort="ascending">Due date</th>
                     </tr>
                  </thead>
                  <tbody role="rowgroup">
                     {loans.map(loan => (
                        <tr role="row" key={loan.loanId}>
                           <th role="rowheader" scope="row">
                              {loan.title}
                              <span className="byline">{loan.author}</span>
                              {loan.edition && <span className="byline">{loan.edition}</span>}
                           </th>
                           <td role="cell" className="email">
                              <span className="field-name" aria-hidden="true">Borrower</span>
                              {loan.borrowerEmail || 'Email unavailable'}
                           </td>
                           <td role="cell">
                              <span className="field-name" aria-hidden="true">Borrowed</span>
                              <time dateTime={loan.borrowedAt}>
                                 {loanDateFormatter.format(new Date(loan.borrowedAt))}
                              </time>
                           </td>
                           <td role="cell" className="due">
                              <span className="field-name" aria-hidden="true">Due date</span>
                              <time dateTime={loan.dueAt}>
                                 {loanDateFormatter.format(new Date(loan.dueAt))}
                              </time>
                           </td>
                        </tr>
                     ))}
                  </tbody>
               </table>
            </div>
         )}
      </section>
   )
}

const removedEndpoint = '/api/librarian/removed-books'

function RemovedBooks({ onRestored }) {
   const [open, setOpen] = useState(false)
   const [books, setBooks] = useState([])
   const [selected, setSelected] = useState([])
   const [target, setTarget] = useState(null)
   const [busy, setBusy] = useState(false)
   const [error, setError] = useState('')
   const [notice, setNotice] = useState('')

   async function load() {
      setOpen(true)
      setBusy(true)
      setNotice('')
      setError('')
      setTarget(null)
      setSelected([])
      setBooks([])
      try {
         const response = await fetch(removedEndpoint, { cache: 'no-store' })
         if (!response.ok) throw new Error()
         const rows = await response.json()
         if (!Array.isArray(rows)) throw new Error()
         setBooks(rows)
      } catch {
         setError('Could not load archived books. Check your librarian session and refresh.')
      } finally {
         setBusy(false)
      }
   }

   async function apply(deleting) {
      if (busy || (deleting ? !target : target || !selected.length)) return
      const rows = deleting ? [target] : books.filter(book => selected.includes(book.id))
      if (!rows.length) return
      setBusy(true)
      setError('')
      setNotice('')
      try {
         const response = deleting
            ? await fetch(removedEndpoint + '/' + target.id + '?' +
               new URLSearchParams({ archivedAt: target.archivedAt }), { method: 'DELETE' })
            : await fetch(removedEndpoint + '/restore', {
               method: 'POST',
               headers: { 'Content-Type': 'application/json' },
               body: JSON.stringify(rows.map(({ id, archivedAt }) => ({ id, archivedAt }))),
            })
         if (!response.ok) {
            const result = await response.json().catch(() => null)
            setError(result?.message || 'Could not complete the request. Refresh the list and check your session.')
            return
         }
         setBooks(current => current.filter(book => !rows.some(row => row.id === book.id)))
         setNotice(deleting ? 'Permanently deleted “' + target.title + '”.'
            : rows.length === 1 ? 'Restored “' + rows[0].title + '” to the catalogue.'
            : 'Restored ' + rows.length + ' books to the catalogue.')
         if (!deleting) onRestored()
      } catch {
         setError('Could not confirm the result. Refresh the list before trying again.')
      } finally {
         setSelected([])
         setTarget(null)
         setBusy(false)
      }
   }

   function details(book) {
      return <>
         <strong>{book.title}</strong> — {book.author}
         {book.edition && <span> ({book.edition})</span>}
         <small className="d-block text-body-secondary">
            Archived {noticeDateFormatter.format(new Date(book.archivedAt))} · ID {book.id.slice(0, 8)}
         </small>
      </>
   }

   return (
      <>
         <button type="button" className="btn btn-outline-primary" disabled={busy}
            aria-expanded={open} aria-controls="removed-books"
            onClick={() => open ? setOpen(false) : load()}>
            {open ? 'Hide archive' : 'View archive'}
         </button>
         <section hidden={!open} id="removed-books" className="order-last w-100 text-start border rounded-3 p-3 mt-3"
            aria-labelledby="removed-title">
            <div className="d-flex flex-wrap gap-2 justify-content-between align-items-center">
               <h2 id="removed-title" className="h5 mb-0">Archived books</h2>
               <button type="button" className="btn btn-outline-secondary" disabled={busy}
                  onClick={load}>Refresh list</button>
            </div>
            {busy && <p role="status">Please wait…</p>}
            {error && <p role="alert" className="text-danger mt-2">{error}</p>}
            {notice && <p role="status" className="text-success mt-2">{notice}</p>}
            {!busy && !error && !books.length && <p className="mt-3">No archived books.</p>}
            {books.length > 0 && !target && (
               <fieldset disabled={busy} className="mt-3">
                  <legend className="fs-6">Select one or more books to restore, or one book to delete permanently.</legend>
                  {books.map(book => (
                     <label key={book.id} className="d-flex gap-3 border-top py-3 align-items-start">
                        <input type="checkbox" className="form-check-input flex-shrink-0"
                           checked={selected.includes(book.id)}
                           onChange={event => {
                              setNotice('')
                              setSelected(event.target.checked ? [...selected, book.id]
                                 : selected.filter(id => id !== book.id))
                           }} />
                        <span className="text-break">{details(book)}</span>
                     </label>
                  ))}
                  <div className="d-flex flex-wrap justify-content-between gap-3 border-top pt-3">
                     <button type="button" className="btn btn-primary" disabled={!selected.length}
                        onClick={() => apply(false)}>Restore to catalogue ({selected.length})</button>
                     <button type="button" className="btn btn-outline-danger" disabled={selected.length !== 1}
                        onClick={() => setTarget(books.find(book => book.id === selected[0]))}>
                        Delete permanently…
                     </button>
                  </div>
               </fieldset>
            )}
            {target && (
               <div className="alert alert-danger mt-3 mb-0" role="alert">
                  <h3 className="h5">Permanently delete this book?</h3>
                  <p>{details(target)}</p>
                  <p>This erases the book record, EPUB, chapters, all bookmarks, past loans and expiry notices.
                     This cannot be undone.</p>
                  <div className="d-flex flex-wrap gap-2">
                     <button type="button" className="btn btn-light" disabled={busy}
                        onClick={() => setTarget(null)}>Cancel</button>
                     <button type="button" className="btn btn-danger" disabled={busy}
                        onClick={() => apply(true)}>Yes, permanently delete this book</button>
                  </div>
               </div>
            )}
         </section>
      </>
   )
}

function CatalogueRemoval({ onArchived }) {
   const [open, setOpen] = useState(false)
   const [field, setField] = useState('title')
   const [term, setTerm] = useState('')
   const [matches, setMatches] = useState(null)
   const [searching, setSearching] = useState(false)
   const [actionError, setActionError] = useState('')
   const [notice, setNotice] = useState('')
   const [confirmId, setConfirmId] = useState(null)
   const [archiving, setArchiving] = useState(false)

   async function archiveBook(book) {
      if (!onArchived || archiving || confirmId !== book.id) return
      setArchiving(true)
      setActionError('')
      setNotice('')
      try {
         const response = await fetch(`/api/books/${encodeURIComponent(book.id)}`, {
            method: 'DELETE',
         })
         if (!response.ok) {
            const result = await response.json().catch(() => null)
            if (response.status === 409) {
               throw new Error(result?.message || 'This book has active loans and cannot be archived.')
            }
            throw new Error(result?.message || `Could not archive the book (HTTP ${response.status}).`)
         }
         setMatches(null)
         onArchived(book.id)
         setNotice(`Moved “${book.title}” to the archive.`)
      } catch (error) {
         setActionError(error instanceof TypeError
            ? 'Could not confirm the move to the archive. Check the catalogue before trying again.'
            : error.message)
      } finally {
         setConfirmId(null)
         setArchiving(false)
      }
   }

   const selected = matches?.find(book => book.id === confirmId)

   function resetResults() {
      setMatches(null)
      setConfirmId(null)
      setActionError('')
      setNotice('')
   }

   async function search(event) {
      event.preventDefault()
      const text = term.trim()
      if (!text || searching || archiving) return
      resetResults()
      setSearching(true)
      try {
         const response = await fetch('/api/books/search?' + new URLSearchParams({ term: text }), {
            cache: 'no-store',
         })
         if (!response.ok) throw new Error()
         const books = await response.json()
         // The catalogue search matches both fields. Keep only the chosen field.
         setMatches(books.filter(book => book[field]?.toLowerCase().includes(text.toLowerCase())))
      } catch {
         setActionError('Could not search the catalogue. Please try again.')
      } finally {
         setSearching(false)
      }
   }

   return (
      <>
         <button type="button" className="btn btn-outline-danger"
            aria-expanded={open} aria-controls="catalogue-removal"
            disabled={archiving || searching}
            onClick={() => { resetResults(); setTerm(''); setOpen(!open) }}>
            {open ? 'Close archive search' : 'Move to archive'}
         </button>
         <section id="catalogue-removal" hidden={!open} aria-label="Move a book to the archive"
            className="order-last w-100 border rounded-3 p-3 mt-3 text-start">
            <h2 className="h5">Find a book to archive</h2>
            <form onSubmit={search} className="row g-2 align-items-end">
               <div className="col-sm-3">
                  <label className="form-label" htmlFor="remove-field">Search by</label>
                  <select id="remove-field" className="form-select" value={field}
                     disabled={searching || archiving}
                     onChange={e => { setField(e.target.value); resetResults() }}>
                     <option value="title">Title</option>
                     <option value="author">Author</option>
                  </select>
               </div>
               <div className="col-sm">
                  <label className="form-label" htmlFor="remove-query">
                     {field === 'title' ? 'Book title' : 'Author name'}
                  </label>
                  <input id="remove-query" type="search" className="form-control" required
                     value={term} disabled={searching || archiving}
                     onChange={e => { setTerm(e.target.value); resetResults() }} />
               </div>
               <div className="col-sm-auto">
                  <button className="btn btn-primary" type="submit"
                     disabled={!term.trim() || searching || archiving}>
                     {searching ? 'Searching…' : 'Search'}
                  </button>
               </div>
            </form>
            {matches?.length === 0 && <p role="status" className="mt-3">No matching books found.</p>}
            {matches?.length > 0 && (
               <fieldset className="mt-3" disabled={archiving}>
                  <legend className="fs-6 fw-semibold">Select one book</legend>
                  {matches.map(book => (
                     <label key={book.id} className="d-flex align-items-start gap-2 border-top py-2">
                        <input type="radio" name="removal-choice" className="form-check-input"
                           checked={confirmId === book.id}
                           onChange={() => { setConfirmId(book.id); setActionError('') }} />
                        <span><strong>{book.title}</strong> — {book.author}
                           {book.edition && <span className="d-block small">{book.edition}</span>}
                        </span>
                     </label>
                  ))}
               </fieldset>
            )}
            {selected && (
               <div className="border-top pt-3">
                  <p>Move “{selected.title}” by {selected.author}
                     {selected.edition ? ` (${selected.edition})` : ''} to the archive?</p>
                  <button type="button" className="btn btn-danger me-2" disabled={archiving}
                     onClick={() => archiveBook(selected)}>
                     {archiving ? 'Archiving…' : 'Confirm move to archive'}
                  </button>
                  <button type="button" className="btn btn-outline-secondary" disabled={archiving}
                     onClick={() => setConfirmId(null)}>Cancel</button>
               </div>
            )}
            {actionError && <p role="alert" className="text-danger mt-3">{actionError}</p>}
            {notice && <p role="status" className="text-success mt-3">{notice}</p>}
         </section>
      </>
   )
}

function CatalogueResultsAndLoans({ books, reader, onEdited, isVisitor, filterLabel }) {
   // null means loading. An empty array means there are no active loans.
   const [loans, setLoans] = useState(null)
   const [loanError, setLoanError] = useState('')
   const [memberAccessDenied, setMemberAccessDenied] = useState(false)
   const [reloadCount, setReloadCount] = useState(0)

   const [borrowingId, setBorrowingId] = useState(null)
   const [readingLoan, setReadingLoan] = useState(null)
   const [extendingId, setExtendingId] = useState(null)
   const [confirmReturnId, setConfirmReturnId] = useState(null)
   const [returningId, setReturningId] = useState(null)
   const [actionError, setActionError] = useState('')
   const [notice, setNotice] = useState('')

   useEffect(() => {
      if (!notice) return

      const timer = setTimeout(() => setNotice(''), 5000)
      return () => clearTimeout(timer)
   }, [notice])

   const actionPending =
      borrowingId !== null || returningId !== null || extendingId !== null

   useEffect(() => {
      if (!reader) return

      const controller = new AbortController()

      async function loadLoans() {
         try {
            const response = await fetch('/api/me/loans', {
               signal: controller.signal,
            })

            if (controller.signal.aborted) return

            if (response.status === 403) {
               setMemberAccessDenied(true)
               return
            }

            if (response.status === 401) {
               throw new Error('Your session has expired. Please sign in again.')
            }

            if (!response.ok) {
               throw new Error(`Could not load your loans (HTTP ${response.status}).`)
            }

            const activeLoans = await response.json()

            if (!controller.signal.aborted) {
               setLoans(activeLoans)
            }
         } catch (error) {
            if (!controller.signal.aborted) {
               setLoanError(error.message)
            }
         }
      }

      // Skip a request if React already cleaned up this effect during setup.
      queueMicrotask(() => {
         if (!controller.signal.aborted) loadLoans()
      })
      return () => controller.abort()
   }, [reader, reloadCount])

   function refreshLoans() {
      setConfirmReturnId(null)
      setLoans(null)
      setLoanError('')
      setReloadCount(count => count + 1)
   }

   async function borrowBook(book) {
      setBorrowingId(book.id)
      setActionError('')
      setNotice('')

      try {
         const response = await fetch('/api/me/loans', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ bookId: book.id }),
         })

         if (!response.ok) {
            const problem = await response.json().catch(() => null)

            if (problem?.code === 'already_borrowed') {
               refreshLoans()
            }

            if (response.status === 401) {
               throw new Error('Your session has expired. Please sign in again.')
            }

            throw new Error(
               problem?.message ?? `Could not borrow the book (HTTP ${response.status}).`
            )
         }

         setNotice(`You borrowed ${book.title}.`)
         refreshLoans()
      } catch (error) {
         setActionError(error.message)
      } finally {
         setBorrowingId(null)
      }
   }

   async function returnLoan(loan) {
      if (confirmReturnId !== loan.loanId || actionPending) return
      setReturningId(loan.loanId)
      setActionError('')
      setNotice('')

      try {
         const response = await fetch(`/api/me/loans/${loan.loanId}/return`, {
            method: 'POST',
         })

         if (!response.ok) {
            const problem = await response.json().catch(() => null)

            if (problem?.code === 'loan_not_active') {
               refreshLoans()
            }

            if (response.status === 401) {
               throw new Error('Your session has expired. Please sign in again.')
            }

            throw new Error(
               problem?.message ?? `Could not return the book (HTTP ${response.status}).`
            )
         }

         setNotice(`You returned ${loan.title}.`)
         refreshLoans()
      } catch (error) {
         setActionError(error.message)
      } finally {
         setReturningId(null)
      }
   }

   async function extendLoan(loan) {
      setExtendingId(loan.loanId)
      setActionError('')
      setNotice('')

      try {
         const response = await fetch(`/api/me/loans/${loan.loanId}/extend`, {
            method: 'POST',
         })

         if (!response.ok) {
            const problem = await response.json().catch(() => null)

            if (response.status === 401) {
               throw new Error('Your session has expired. Please sign in again.')
            }

            if (response.status === 404 || response.status === 409) {
               refreshLoans()
            }

            throw new Error(
               problem?.message ?? 'Could not extend this loan. Please try again.'
            )
         }

         const updatedLoan = await response.json()
         const dueDate = dateFormatter.format(new Date(updatedLoan.dueAt))

         setNotice(`You extended ${loan.title}. It is now due on ${dueDate}.`)
         refreshLoans()
      } catch (error) {
         setActionError(error instanceof TypeError
            ? 'Could not confirm the extension. Reload the page to check the due date.'
            : error.message)
      } finally {
         setExtendingId(null)
      }
   }

   if (readingLoan) {
      return (
         <Suspense fallback={<p role="status" className="my-3">Loading the reader…</p>}>
            <LazyReader
               loan={readingLoan}
               onBack={() => {
                  setReadingLoan(null)
                  refreshLoans()
               }}
            />
         </Suspense>
      )
   }

   return (
      <>
         {books.length > 0 && (
            <section aria-labelledby="available-books-heading" className="my-4">
               <h2 id="available-books-heading">Available books ({books.length})</h2>
               {filterLabel && <p>Results for {filterLabel}</p>}
               {isVisitor && (
                  <p className="text-body-secondary">
                     Sign in or become a member to borrow e-books.
                  </p>
               )}
               <ul className="list-group" aria-label="Catalogue results">
                  {books.map(book => {
                     const alreadyBorrowed = loans?.some(loan => loan.bookId === book.id)

                     let buttonText = 'Borrow'
                     if (alreadyBorrowed) buttonText = 'Already borrowed'
                     if (borrowingId === book.id) buttonText = 'Borrowing…'

                     return (
                        <li key={book.id} className={onEdited ? 'list-group-item editable-book' : 'list-group-item'}>
                           <strong>{book.title}</strong>
                           <span className="d-block">{book.author}</span>

                           {onEdited && (
                              <BookEditor book={book} onSaved={onEdited} />
                           )}

                           {reader && !memberAccessDenied && (
                              <button
                                 type="button"
                                 className="btn btn-outline-primary btn-sm mt-2"
                                 disabled={loans === null || alreadyBorrowed || actionPending}
                                 onClick={() => borrowBook(book)}
                              >
                                 {buttonText}
                              </button>
                           )}
                        </li>
                     )
                  })}
               </ul>
            </section>
         )}

         {notice && <p role="status" className="alert alert-success mt-3">{notice}</p>}
         {actionError && <p role="alert" className="text-danger mt-2">{actionError}</p>}

         {reader && !memberAccessDenied && (
            <section aria-labelledby="loans-heading" className="my-4">
               <h2 id="loans-heading">My Loans{loans !== null && !loanError ? ` (${loans.length})` : ''}</h2>

               <ExpiryNotices reloadCount={reloadCount} />

               {loanError ? (
                  <div>
                     <p role="alert" className="text-danger">{loanError}</p>

                     <button
                        type="button"
                        className="btn btn-outline-secondary"
                        onClick={refreshLoans}
                     >
                        Retry
                     </button>
                  </div>
               ) : loans === null ? (
                  <p role="status">Loading your loans…</p>
               ) : loans.length === 0 ? (
                  <p>You have no active loans.</p>
               ) : (
                  <ul className="list-group">
                     {loans.map(loan => (
                        <li key={loan.loanId} className="list-group-item">
                           <strong>{loan.title}</strong>
                           <span className="d-block">{loan.author}</span>

                           <span className="d-block">
                              Due{' '}
                              <time dateTime={loan.dueAt}>
                                 {dateFormatter.format(new Date(loan.dueAt))}
                              </time>
                           </span>

                           <button
                              type="button"
                              className="btn btn-primary btn-sm mt-2 me-2"
                              disabled={actionPending}
                              onClick={() => { setConfirmReturnId(null); setReadingLoan(loan) }}
                           >
                              Read
                           </button>

                           {loan.canExtend && (
                              <button
                                 type="button"
                                 className="btn btn-outline-primary btn-sm mt-2 me-2"
                                 disabled={actionPending}
                                 onClick={() => extendLoan(loan)}
                              >
                                 {extendingId === loan.loanId ? 'Extending…' : 'Extend'}
                              </button>
                           )}

                           <button
                              type="button"
                              className="btn btn-outline-secondary btn-sm mt-2"
                              disabled={actionPending}
                              aria-expanded={confirmReturnId === loan.loanId}
                              onClick={() => {
                                 setActionError('')
                                 setConfirmReturnId(loan.loanId)
                              }}
                           >
                              Return
                           </button>

                           {confirmReturnId === loan.loanId && (
                              <div className="border rounded-3 bg-light p-3 mt-3"
                                   role="group" aria-labelledby={`return-${loan.loanId}`}>
                                 <p id={`return-${loan.loanId}`} aria-live="polite">
                                    Are you sure you want to return <strong>{loan.title}</strong>?
                                 </p>
                                 <div className="d-flex flex-wrap gap-3">
                                    <button type="button" className="btn btn-primary"
                                            disabled={actionPending}
                                            onClick={() => returnLoan(loan)}>
                                       {returningId === loan.loanId ? 'Returning…' : 'Confirm return'}
                                    </button>
                                    <button type="button" className="btn btn-outline-secondary"
                                            disabled={actionPending}
                                            onClick={() => setConfirmReturnId(null)}>
                                       Cancel
                                    </button>
                                 </div>
                              </div>
                           )}
                        </li>
                     ))}
                  </ul>
               )}
            </section>
         )}
      </>
   )
}

function ExpiryNotices({ reloadCount }) {
   const [notices, setNotices] = useState([])
   const [error, setError] = useState('')
   const [retry, setRetry] = useState(0)

   useEffect(() => {
      const controller = new AbortController()

      async function loadNotices() {
         setError('')

         try {
            const response = await fetch('/api/me/notices', {
               signal: controller.signal,
               cache: 'no-store',
            })

            if (!response.ok) {
               throw new Error(response.status === 401
                  ? 'Your session has expired. Please sign in again.'
                  : 'Could not load your expiry notices. Please try again.')
            }

            const result = await response.json()

            if (!controller.signal.aborted) {
               setNotices(result)
            }
         } catch (error) {
            if (!controller.signal.aborted) {
               setError(error instanceof TypeError
                  ? 'Could not reach the server to check your expiry notices.'
                  : error.message)
            }
         }
      }

      // Skip a request if React already cleaned up this effect during setup.
      queueMicrotask(() => {
         if (!controller.signal.aborted) loadNotices()
      })
      return () => controller.abort()
   }, [reloadCount, retry])

   if (error) {
      return (
         <div>
            <p role="alert">{error}</p>

            <button
               type="button"
               className="btn btn-outline-secondary"
               onClick={() => setRetry(count => count + 1)}
            >
               Retry expiry notices
            </button>
         </div>
      )
   }

   if (notices.length === 0) return null

   return (
      <section className="mt-3" aria-labelledby="expiry-heading">
         <h3 id="expiry-heading">Expiry notices</h3>

         <ul className="list-group">
            {notices.map(notice => (
               <li key={notice.loanId} className="list-group-item">
                  <strong>{notice.title}</strong>

                  <span className="d-block">
                     Your loan expired on{' '}
                     <time dateTime={notice.expiredAt}>
                        {noticeDateFormatter.format(new Date(notice.expiredAt))}
                     </time>.
                  </span>

                  <span className="d-block">
                     Eligible to borrow again from{' '}
                     <time dateTime={notice.eligibleAgainAt}>
                        {noticeDateFormatter.format(new Date(notice.eligibleAgainAt))}
                     </time>.
                  </span>
               </li>
            ))}
         </ul>
      </section>
   )
}

export default App