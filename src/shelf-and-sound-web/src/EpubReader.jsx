import { useEffect, useRef, useState } from 'react'
import ePub from 'epubjs'

const fontSizeKey = 'shelf-and-sound.reader.font-size'
const minimumFontSize = 75
const maximumFontSize = 200
const fontSizeStep = 10

function getPreferredFontSize() {
   try {
      const value = Number(localStorage.getItem(fontSizeKey))

      if (value >= minimumFontSize && value <= maximumFontSize) {
         return value
      }
   } catch {
      // The book can still be read when browser storage is unavailable.
   }

   return 100
}

async function getApiError(response, fallback) {
   const problem = await response.json().catch(() => null)
   return problem?.message || `${fallback} (HTTP ${response.status}).`
}

// Locate the publisher's package document relative to this loan.
async function getPackageUrl(baseUrl, signal) {
   const root = new URL(baseUrl + '/resources/', window.location.origin)
   const response = await fetch(new URL('META-INF/container.xml', root), {
      signal,
      credentials: 'same-origin',
      cache: 'no-store',
   })
   if (!response.ok) {
      throw new Error(await getApiError(response, 'Could not open the EPUB container'))
   }

   const xml = new DOMParser().parseFromString(await response.text(), 'application/xml')
   const path = xml.getElementsByTagNameNS('*', 'rootfile')[0]?.getAttribute('full-path')
   if (!path || xml.querySelector('parsererror')) {
      throw new Error('The EPUB container has no valid package path.')
   }

   const url = new URL(path.split('/').map(encodeURIComponent).join('/'), root)
   if (!url.href.startsWith(root.href)) {
      throw new Error('The EPUB package path is outside this book.')
   }
   return url.href
}

export default function EpubReader({ loan, onBack }) {
   const dialogRef = useRef(null)
   const viewerRef = useRef(null)
   const renditionRef = useRef(null)
   const currentLocationRef = useRef(null)
   const sessionRef = useRef(null)

   const [fontSize, setFontSize] = useState(getPreferredFontSize)
   const fontSizeRef = useRef(fontSize)

   const [useFullFile, setUseFullFile] = useState(false)
   const [phase, setPhase] = useState('loading')
   const [savedLocation, setSavedLocation] = useState(null)
   const [hasLocation, setHasLocation] = useState(false)
   const [saving, setSaving] = useState(false)
   const [notice, setNotice] = useState('')
   const [error, setError] = useState('')

   const baseUrl = `/api/me/loans/${encodeURIComponent(loan.loanId)}`

   useEffect(() => {
      const dialog = dialogRef.current
      dialog.showModal()

      return () => dialog.close()
   }, [])

   useEffect(() => {
      const controller = new AbortController()
      const { signal } = controller
      const host = viewerRef.current
      let book

      sessionRef.current = controller
      currentLocationRef.current = null
      setPhase('loading')
      setHasLocation(false)
      setSavedLocation(null)
      setNotice('')
      setError('')
      setSaving(false)

      async function openBook() {
         try {
            let bookmark = null

            // A bookmark lookup failure should still allow reading.
            try {
               const response = await fetch(`${baseUrl}/bookmark`, {
                  signal,
                  credentials: 'same-origin',
                  cache: 'no-store',
               })

               if (!response.ok) {
                  throw new Error(await getApiError(
                     response,
                     'Could not load your saved place'
                  ))
               }

               const data = await response.json()
               bookmark = data.location
            } catch (bookmarkError) {
               if (signal.aborted) return
               setNotice(bookmarkError.message)
            }

            if (useFullFile) {
               // Only download the archive when the reader explicitly requests it.
               const response = await fetch(`${baseUrl}/file`, {
                  signal,
                  credentials: 'same-origin',
                  cache: 'no-store',
               })
               if (!response.ok) {
                  throw new Error(await getApiError(response, 'Could not open the original EPUB'))
               }
               const bytes = await response.arrayBuffer()
               if (signal.aborted) return
               book = ePub()
               await book.open(bytes, 'binary')
            } else {
               const packageUrl = await getPackageUrl(baseUrl, signal)
               if (signal.aborted) return
               book = ePub()
               await book.open(packageUrl, 'opf')
            }
            if (signal.aborted) return

            const rendition = book.renderTo(host, {
               width: '100%',
               height: '100%',
               manager: 'continuous',
               flow: 'scrolled',
               spread: 'none',
               allowScriptedContent: false,
            })

            renditionRef.current = rendition
            rendition.themes.fontSize(`${fontSizeRef.current}%`)

            // A CFI identifies a passage even when the text size changes.
            // Scrolling updates the local position. Only the Save button
            // writes that position to the member's bookmark.
            rendition.on('relocated', location => {
               if (signal.aborted) return

               const cfi = location?.start?.cfi
               if (cfi) {
                  currentLocationRef.current = cfi
                  setHasLocation(true)
               }
            })

            if (bookmark) {
               setSavedLocation(bookmark)
               setPhase('choose')
               return
            }

            await rendition.display()
            if (!signal.aborted) setPhase('reading')
         } catch (openError) {
            if (signal.aborted) return

            setError(openError.message || 'Could not display this EPUB.')
            setPhase('error')
         }
      }

      openBook()

      return () => {
         controller.abort()
         renditionRef.current = null
         currentLocationRef.current = null
         sessionRef.current = null
         book?.destroy()
      }
   }, [baseUrl, useFullFile])

   async function startReading(location) {
      const session = sessionRef.current
      const rendition = renditionRef.current
      if (!session || !rendition) return

      setPhase('opening')
      setError('')

      try {
         if (location) {
            await rendition.display(location)
         } else {
            await rendition.display()
         }

         if (!session.signal.aborted) setPhase('reading')
      } catch {
         if (session.signal.aborted) return

         setError(location
            ? 'Could not open your saved passage. You can start from the beginning.'
            : 'Could not display the beginning of this book.')
         setPhase('choose')
      }
   }

   function changeFontSize(amount) {
      const next = Math.max(
         minimumFontSize,
         Math.min(maximumFontSize, fontSizeRef.current + amount)
      )

      renditionRef.current?.themes.fontSize(`${next}%`)
      fontSizeRef.current = next
      setFontSize(next)

      try {
         localStorage.setItem(fontSizeKey, String(next))
      } catch {
         // The chosen size still applies during this reading session.
      }
   }

   async function saveMyPlace() {
      const session = sessionRef.current
      const location = currentLocationRef.current
      if (!session || !location || saving) return

      setSaving(true)
      setNotice('')
      setError('')

      try {
         const response = await fetch(`${baseUrl}/bookmark`, {
            method: 'PUT',
            signal: session.signal,
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ location }),
         })

         if (!response.ok) {
            throw new Error(await getApiError(
               response,
               'Could not save your place'
            ))
         }

         if (!session.signal.aborted) {
            setSavedLocation(location)
            setNotice('Place saved.')
         }
      } catch (saveError) {
         if (!session.signal.aborted) {
            setError(saveError.message || 'Could not save your place.')
         }
      } finally {
         if (!session.signal.aborted) setSaving(false)
      }
   }

   return (
      <dialog
         ref={dialogRef}
         aria-labelledby="publication-title"
         onCancel={event => {
            event.preventDefault()
            onBack()
         }}
         style={{
            position: 'fixed',
            inset: 0,
            margin: 0,
            padding: 0,
            border: 0,
            width: '100%',
            maxWidth: 'none',
            height: '100%',
            maxHeight: 'none',
            backgroundColor: '#faf9f5',
            color: '#24211e',
            textAlign: 'left',
         }}
      >
         <div style={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
            <header className="d-flex align-items-center gap-2 flex-wrap px-3 py-2 border-bottom">
               <button
                  type="button"
                  className="btn btn-outline-secondary"
                  onClick={onBack}
               >
                  Back to My Loans
               </button>

               <h2 id="publication-title" className="h6 m-0 me-auto">
                  {loan.title}
               </h2>

               {phase === 'reading' && (
                  <>
                     <div
                        className="btn-group"
                        role="group"
                        aria-label="Reading text size"
                     >
                        <button
                           type="button"
                           className="btn btn-outline-secondary"
                           aria-label="Decrease text size"
                           disabled={fontSize <= minimumFontSize}
                           onClick={() => changeFontSize(-fontSizeStep)}
                        >
                           A−
                        </button>

                        <button
                           type="button"
                           className="btn btn-outline-secondary"
                           aria-label="Increase text size"
                           disabled={fontSize >= maximumFontSize}
                           onClick={() => changeFontSize(fontSizeStep)}
                        >
                           A+
                        </button>
                     </div>

                     <span aria-label="Current text size">{fontSize}%</span>

                     <button
                        type="button"
                        className="btn btn-primary"
                        disabled={!hasLocation || saving}
                        onClick={saveMyPlace}
                     >
                        {saving ? 'Saving…' : 'Save my place'}
                     </button>
                  </>
               )}
            </header>

            {(phase === 'loading' || phase === 'opening') && (
               <p role="status" className="m-3">Opening book…</p>
            )}

            {error && (
               <p role="alert" className="m-3 text-danger">{error}</p>
            )}

            {error && !useFullFile && (phase === 'error' || phase === 'choose') && (
               <div className="mx-3 mb-3">
                  <button type="button" className="btn btn-outline-secondary"
                     onClick={() => setUseFullFile(true)}>
                     Open full EPUB instead
                  </button>
               </div>
            )}

            {notice && (
               <p role="status" className="mx-3 my-2">{notice}</p>
            )}

            {phase === 'choose' && (
               <section className="m-3" aria-labelledby="bookmark-heading">
                  <h3 id="bookmark-heading" className="h5">
                     Where would you like to start?
                  </h3>

                  <div className="d-flex gap-2 flex-wrap">
                     <button
                        type="button"
                        className="btn btn-primary"
                        onClick={() => startReading(savedLocation)}
                     >
                        Continue from saved place
                     </button>

                     <button
                        type="button"
                        className="btn btn-outline-secondary"
                        onClick={() => startReading(null)}
                     >
                        Start from beginning
                     </button>
                  </div>
               </section>
            )}

            <div
               ref={viewerRef}
               style={{
                  flex: '1 1 0',
                  minHeight: 0,
                  width: '100%',
                  maxWidth: '64rem',
                  margin: '0 auto',
                  backgroundColor: 'white',
               }}
            />
         </div>
      </dialog>
   )
}