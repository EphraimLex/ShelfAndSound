import { useEffect, useRef, useState } from 'react'
import ReaderAccount from './ReaderAccount.jsx'

// Show due dates in the reader's local time zone, for example "8 January 2027".
const dateFormatter = new Intl.DateTimeFormat('en-GB', {
   day: 'numeric',
   month: 'long',
   year: 'numeric',
})

function App() {
   // ReaderAccount updates this when the browser session changes.
   const [reader, setReader] = useState(null)

   const [term, setTerm] = useState('')
   const [browseBy, setBrowseBy] = useState('title')
   const [firstLetter, setFirstLetter] = useState('')
   const [books, setBooks] = useState([])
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
      setSearchLabel('')
      setLoading(false)
      setError('')
   }

   async function searchBooks(parameters, label) {
      // Only the most recent catalogue search should update the results.
      activeRequest.current?.abort()

      const controller = new AbortController()
      activeRequest.current = controller

      setSearchLabel(label)
      setBooks([])
      setLoading(true)
      setError('')

      try {
         const query = new URLSearchParams(parameters)
         const response = await fetch(`/api/books/search?${query}`, {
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

   return (
      <main className="container py-4">
         <h1>Shelf &amp; Sound</h1>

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
                     onChange={(event) => {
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
                           onChange={(event) => setBrowseBy(event.target.value)}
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
                           onChange={(event) => {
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

            {(searchLabel || term || firstLetter) && (
               <button
                  type="button"
                  className="btn btn-link px-0 mt-2"
                  onClick={clearSearch}
               >
                  Clear search
               </button>
            )}

            <div role="status" className="mt-3">
               {loading && <p>Searching…</p>}

               {searchLabel && !loading && !error && (
                  <p>
                     {books.length === 0
                        ? `No books found for ${searchLabel}.`
                        : `${books.length} ${books.length === 1 ? 'book' : 'books'} found for ${searchLabel}.`}
                  </p>
               )}
            </div>

            {error && <p role="alert">{error}</p>}
         </section>

         {/* Switching accounts clears the previous reader's loans and messages. */}
         <CatalogueResultsAndLoans
            key={reader?.email ?? 'visitor'}
            books={books}
            reader={reader}
         />

         <ReaderAccount reader={reader} setReader={setReader} />
      </main>
   )
}

function CatalogueResultsAndLoans({ books, reader }) {
   // null means the list is loading. An empty array means no active loans.
   const [loans, setLoans] = useState(null)
   const [loanError, setLoanError] = useState('')
   const [memberAccessDenied, setMemberAccessDenied] = useState(false)
   const [reloadCount, setReloadCount] = useState(0)

   const [borrowingId, setBorrowingId] = useState(null)
   const [readingLoan, setReadingLoan] = useState(null)
   const [extendingId, setExtendingId] = useState(null)
   const [returningId, setReturningId] = useState(null)
   const [actionError, setActionError] = useState('')
   const [notice, setNotice] = useState('')

   // Keep the action buttons disabled while a borrow, return, or extension is in progress.
   const actionPending = borrowingId !== null || returningId !== null || extendingId !== null

   useEffect(() => {
      if (!reader) return

      const controller = new AbortController()

      async function loadLoans() {
         try {
            const response = await fetch('/api/me/loans', {
               signal: controller.signal,
            })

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

      loadLoans()
      return () => controller.abort()
   }, [reader, reloadCount])

   function refreshLoans() {
      setLoans(null)
      setLoanError('')
      setReloadCount(count => count + 1)
   }

   async function borrowBook(book) {
      setBorrowingId(book.id)
      setActionError('')
      setNotice('')

      try {
         // Borrow by book ID. The sign-in cookie identifies the member.
         const response = await fetch('/api/me/loans', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ bookId: book.id }),
         })

         if (!response.ok) {
            const problem = await response.json().catch(() => null)

            // The member may already have borrowed this book in another tab.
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
      setReturningId(loan.loanId)
      setActionError('')
      setNotice('')

      try {
         // Return by loan ID. Two members borrowing one book have different loans.
         const response = await fetch(`/api/me/loans/${loan.loanId}/return`, {
            method: 'POST',
         })

         if (!response.ok) {
            const problem = await response.json().catch(() => null)

            // A return in Postman or another tab can leave this list out of date.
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

         // Use the displayed title to confirm which book was returned.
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
            throw new Error(problem?.message ?? 'Could not extend this loan. Please try again.')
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
         <ChapterReader loan={readingLoan} onBack={() => {
            setReadingLoan(null)
            refreshLoans()
         }} />
      )
   }

   return (
      <>
         {books.length > 0 && (
            <ul className="list-group" aria-label="Catalogue results">
               {books.map(book => {
                  const alreadyBorrowed = loans?.some(loan => loan.bookId === book.id)

                  let buttonText = 'Borrow'
                  if (alreadyBorrowed) buttonText = 'Already borrowed'
                  if (borrowingId === book.id) buttonText = 'Borrowing…'

                  return (
                     <li key={book.id} className="list-group-item">
                        <strong>{book.title}</strong>
                        <span className="d-block">{book.author}</span>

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
         )}

         {notice && <p role="status" className="mt-2">{notice}</p>}
         {actionError && <p role="alert" className="text-danger mt-2">{actionError}</p>}

         {reader && !memberAccessDenied && (
            <section aria-labelledby="loans-heading" className="my-4">
               <h2 id="loans-heading">My Loans</h2>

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
                              onClick={() => setReadingLoan(loan)}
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
                              onClick={() => returnLoan(loan)}
                           >
                              {returningId === loan.loanId ? 'Returning…' : 'Return'}
                           </button>
                        </li>
                     ))}
                  </ul>
               )}
            </section>
         )}
      </>
   )
}

// Both reader requests use the member’s loan ID so the API can check access.
async function fetchReaderData(url, signal) {
   const response = await fetch(url, { signal, cache: 'no-store' })
   if (!response.ok) {
      const problem = await response.json().catch(() => null)
      throw new Error(problem?.message || 'Could not open this book. Go back to My Loans and try again.')
   }
   return response.json()
}

const noticeDateFormatter = new Intl.DateTimeFormat('en-GB', {
   dateStyle: 'long',
   timeStyle: 'short',
})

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
            if (!controller.signal.aborted) setNotices(result)
         } catch (error) {
            if (!controller.signal.aborted) {
               setError(error instanceof TypeError
                  ? 'Could not reach the server to check your expiry notices.'
                  : error.message)
            }
         }
      }

      loadNotices()
      return () => controller.abort()
   }, [reloadCount, retry])

   if (error) {
      return (
         <div>
            <p role="alert">{error}</p>
            <button type="button" className="btn btn-outline-secondary"
               onClick={() => setRetry(count => count + 1)}>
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
                  <span className="d-block">Your loan expired on{' '}
                     <time dateTime={notice.expiredAt}>
                        {noticeDateFormatter.format(new Date(notice.expiredAt))}
                     </time>.
                  </span>
                  <span className="d-block">Eligible to borrow again from{' '}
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

function ChapterReader({ loan, onBack }) {
   const baseUrl = `/api/me/loans/${loan.loanId}/chapters`
   const [chapters, setChapters] = useState(null)
   const [index, setIndex] = useState(0)
   const [chapter, setChapter] = useState(null)
   const [error, setError] = useState('')
   const number = chapters?.[index]?.chapterNumber

   useEffect(() => {
      const controller = new AbortController()

      async function loadList() {
         try {
            const list = await fetchReaderData(baseUrl, controller.signal)
            if (!controller.signal.aborted) setChapters(list)
         } catch (error) {
            if (!controller.signal.aborted) setError(error.message)
         }
      }

      loadList()
      return () => controller.abort()
   }, [baseUrl])

   useEffect(() => {
      if (number == null) return
      const controller = new AbortController()

      async function loadChapter() {
         try {
            const detail = await fetchReaderData(`${baseUrl}/${number}`, controller.signal)
            if (!controller.signal.aborted) setChapter(detail)
         } catch (error) {
            if (!controller.signal.aborted) setError(error.message)
         }
      }

      loadChapter()
      return () => controller.abort()
   }, [baseUrl, number])

   function openChapter(nextIndex) {
      setChapter(null)
      setIndex(nextIndex)
   }

   return (
      <section className="my-4" aria-labelledby="reader-heading">
         <button type="button" className="btn btn-link px-0" onClick={onBack}>
            Back to My Loans
         </button>
         <h2 id="reader-heading">{loan.title}</h2>

         {error ? (
            <p role="alert" className="text-danger">{error}</p>
         ) : chapters?.length === 0 ? (
            <p>This book has no chapters yet.</p>
         ) : !chapter ? (
            <p role="status">Loading your chapter…</p>
         ) : (
            <>
               <h3>Chapter {chapter.chapterNumber} — {chapter.title}</h3>
               <p style={{ whiteSpace: 'pre-wrap', maxWidth: '70ch' }}>{chapter.text}</p>
               <nav aria-label="Chapter navigation" className="d-flex gap-2">
                  <button type="button" className="btn btn-outline-secondary"
                     disabled={index === 0} onClick={() => openChapter(index - 1)}>
                     Previous chapter
                  </button>
                  <button type="button" className="btn btn-outline-primary"
                     disabled={index === chapters.length - 1} onClick={() => openChapter(index + 1)}>
                     Next chapter
                  </button>
               </nav>
            </>
         )}
      </section>
   )
}

export default App