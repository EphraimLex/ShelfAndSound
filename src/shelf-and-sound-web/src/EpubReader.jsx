import { useContext, useEffect, useRef, useState } from 'react'
import './reader.css'
import { ReaderContext } from './ReaderProvider.jsx'

const fontSizeKey = 'shelf-and-sound.reader.font-size'
const minimumFontSize = 75
const maximumFontSize = 200
const fontSizeStep = 10

// Keep zoom local to this browser and loan. The API still stores the original CFI.
function savedZoomKey(loanId) {
   return 'shelf-and-sound.reader.zoom.' + loanId
}

function readSavedZoom(loanId) {
   try {
      const value = Number(localStorage.getItem(savedZoomKey(loanId)))
      if (value >= 100 && value <= 300 && value % 25 === 0) return value
   } catch {
      // Browser storage can be disabled.
   }
   return 100
}

function storeSavedZoom(loanId, value) {
   try {
      localStorage.setItem(savedZoomKey(loanId), String(value))
      return true
   } catch {
      return false
   }
}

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

// Anchor the first fully visible text line in the scrolling EPUB.
function visibleBookmark(rendition) {
   try {
      const viewport = rendition.manager.container.getBoundingClientRect()
      for (const contents of rendition.getContents()) {
         const doc = contents.document
         const frame = doc.defaultView.frameElement.getBoundingClientRect()
         if (frame.bottom <= viewport.top || frame.top >= viewport.bottom) continue

         const top = viewport.top - frame.top - 1
         const bottom = viewport.bottom - frame.top
         const walker = doc.createTreeWalker(doc.body, NodeFilter.SHOW_TEXT)
         const range = doc.createRange()
         for (let node = walker.nextNode(); node; node = walker.nextNode()) {
            if (!node.data.trim()) continue
            range.selectNodeContents(node)
            const box = range.getBoundingClientRect()
            if (!box.width || box.bottom <= top || box.top >= bottom) continue

            // Find the first character on or below the top edge.
            let low = 0
            let high = node.length
            while (low < high) {
               const mid = Math.floor((low + high) / 2)
               range.setStart(node, mid)
               range.setEnd(node, mid + 1)
               if (range.getBoundingClientRect().top < top) low = mid + 1
               else high = mid
            }
            while (low < node.length && /\s/.test(node.data[low])) low++
            if (low >= node.length) continue
            range.setStart(node, low)
            range.setEnd(node, low + 1)
            const rect = range.getBoundingClientRect()
            if (!rect.height || rect.bottom > bottom) continue
            range.collapse(true)
            return contents.cfiFromRange(range)
         }
      }
   } catch {
      // Use the standard EPUB location if frame access is unavailable.
   }
   return null
}

// After the reader controls settle, align the saved character in the
// outer scroller. The EPUB document itself remains untouched.
async function alignBookmark(rendition, location, signal) {
   const container = rendition.manager?.container
   if (!container) return
   let interrupted = false
   const stop = () => { interrupted = true }
   const events = ['wheel', 'touchstart', 'pointerdown', 'keydown']
   for (const event of events) window.addEventListener(event, stop, true)
   try {
      for (const delay of [0, 100, 250, 450]) {
         if (delay) await new Promise(resolve => setTimeout(resolve, delay))
         await new Promise(resolve => requestAnimationFrame(resolve))
         if (signal.aborted || interrupted || !container.isConnected) break
         const range = rendition.getRange(location)
         if (!range) continue
         const doc = range.startContainer.ownerDocument
         const frame = doc.defaultView.frameElement
         const rect = range.getClientRects()[0]
         if (!frame || !rect?.height) continue
         const offset = frame.getBoundingClientRect().top + rect.top
            - container.getBoundingClientRect().top - container.clientTop
         if (Math.abs(offset) > 1) container.scrollTop += offset
      }
   } catch {
      // Keep epub.js's display position for targets without a text range.
   } finally {
      for (const event of events) window.removeEventListener(event, stop, true)
   }
}

export default function EpubReader({ loan, onBack }) {
   const dialogRef = useRef(null)
   const viewerRef = useRef(null)
   const readerRef = useRef(null)
   const factory = useContext(ReaderContext)
   const [fixed, setFixed] = useState(false)
   const [position, setPosition] = useState(null)
   const [zoom, setZoom] = useState(100)
   const [moving, setMoving] = useState(false)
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
      let book, reader

      sessionRef.current = controller
      setFixed(false)
      setPosition(null)
      setZoom(100)
      setMoving(false)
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
               book = factory.createBook()
               await book.open(bytes, 'binary')
            } else {
               const packageUrl = await getPackageUrl(baseUrl, signal)
               if (signal.aborted) return
               book = factory.createBook()
               await book.open(packageUrl, 'opf')
            }
            if (signal.aborted) return

            reader = factory.createReader({
               book, host, signal, visibleBookmark, alignBookmark, size: fontSizeRef.current,
               onLocation(location) {
                  setHasLocation(location.ready)
                  if (reader?.fixed) setPosition(location)
               },
            })
            readerRef.current = reader
            setFixed(reader.fixed)

            if (bookmark) {
               setSavedLocation(bookmark)
               setPhase('choose')
               return
            }

            await reader.display()
            if (!signal.aborted) setPhase('reading')
         } catch (openError) {
            if (signal.aborted) return

            setError(openError.message || 'Could not display this EPUB.')
            setPhase('error')
         }
      }

      // Skip a setup that React has already cleaned up.
      queueMicrotask(() => { if (!signal.aborted) openBook() })

      return () => {
         controller.abort()
         readerRef.current = null
         sessionRef.current = null
         if (reader) reader.close()
         else book?.destroy()
      }
   }, [baseUrl, useFullFile, factory])

   async function startReading(location) {
      const session = sessionRef.current
      const reader = readerRef.current
      if (!session || !reader) return
      setPhase('opening')
      setError('')
      try {
         await reader.display(location)
         if (session.signal.aborted) return
         if (reader.fixed) changeZoom(location ? readSavedZoom(loan.loanId) : 100)
         setPhase('reading')
      } catch {
         if (session.signal.aborted) return

         setError(location
            ? 'Could not open your saved passage. You can start from the beginning.'
            : 'Could not display the beginning of this book.')
         setPhase('choose')
      }
   }

   async function move(direction) {
      const session = sessionRef.current
      if (!session || moving) return
      setMoving(true)
      setError('')
      try {
         await readerRef.current.move(direction)
      } catch {
         if (!session.signal.aborted) setError('Could not turn the page. Try again.')
      } finally {
         if (!session.signal.aborted) setMoving(false)
      }
   }

   function changeZoom(value) {
      readerRef.current.setSize(value)
      setZoom(value)
   }

   function changeFontSize(direction) {
      // Move to the next multiple of ten, including from old 95% or 105% settings.
      const current = fontSizeRef.current / fontSizeStep
      const next = direction === 0 ? 100 : direction > 0
         ? Math.min(maximumFontSize, (Math.floor(current) + 1) * fontSizeStep)
         : Math.max(minimumFontSize, (Math.ceil(current) - 1) * fontSizeStep)

      readerRef.current?.setSize(next)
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
      const location = readerRef.current?.bookmark()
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

         const zoomSaved = !fixed || storeSavedZoom(loan.loanId, zoom)
         if (!session.signal.aborted) {
            setSavedLocation(location)
            setNotice(!zoomSaved
               ? 'Place saved. This browser could not save the zoom level.'
               : fixed ? `Place saved at ${zoom}% zoom on this device.` : 'Place saved.')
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
         className="ss-reader"
         ref={dialogRef}
         aria-labelledby="publication-title"
         onCancel={event => {
            event.preventDefault()
            onBack()
         }}
         style={{
            position: 'fixed',
            overflow: 'hidden',
            inset: 0,
            margin: 0,
            padding: 0,
            border: 0,
            width: '100%',
            maxWidth: 'none',
            maxHeight: 'none',
            backgroundColor: '#faf9f5',
            color: '#24211e',
            textAlign: 'left',
         }}
      >
         <div style={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
            <header className="ss-toolbar border-bottom">
               <button
                  type="button"
                  className="btn btn-outline-secondary"
                  onClick={onBack}
               >
                  Back to My Loans
               </button>

               <h2 title={loan.title} id="publication-title" className="h6 m-0 me-auto text-truncate" style={{ maxWidth: '100%', minWidth: 0 }}>
                  {loan.title}
               </h2>

               {phase === 'reading' && (
                  <>
                     {fixed ? (
                        <div className="ss-controls">
                           <div className="ss-group" role="group" aria-label="Page navigation">
                           <button type="button" className="btn btn-outline-primary"
                              disabled={moving || position?.first} onClick={() => move(-1)}>Previous</button>
                           <span role="status">{position && (
                              `${position.start}${position.end > position.start ? '–' + position.end : ''} / ${position.total}`
                           )}</span>
                           <button type="button" className="btn btn-outline-primary"
                              disabled={moving || position?.last} onClick={() => move(1)}>Next</button>
                           </div>
                           <div className="ss-group" role="group" aria-label="Page zoom">
                           <button type="button" className="btn btn-outline-secondary" aria-label="Zoom out"
                              disabled={zoom <= 100} onClick={() => changeZoom(zoom - 25)}>−</button>
                           <button type="button" className="btn btn-outline-secondary" aria-label="Reset zoom"
                              onClick={() => changeZoom(100)}>{zoom}%</button>
                           <button type="button" className="btn btn-outline-secondary" aria-label="Zoom in"
                              disabled={zoom >= 300} onClick={() => changeZoom(zoom + 25)}>+</button>
                           </div>
                        </div>
                     ) : (
                        <div className="ss-controls">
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
                                 onClick={() => changeFontSize(-1)}
                              >
                                 A−
                              </button>

                              <button
                                 type="button"
                                 className="btn btn-outline-secondary"
                                 aria-label="Increase text size"
                                 disabled={fontSize >= maximumFontSize}
                                 onClick={() => changeFontSize(1)}
                              >
                                 A+
                              </button>
                           </div>

                           <button type="button" className="btn btn-outline-secondary"
                              title="Reset text size to 100%"
                              aria-label={`Text size ${fontSize}%. Reset to 100%`}
                              onClick={() => changeFontSize(0)}>
                              {fontSize}%
                           </button>

                        </div>
                     )}

                     <button
                        type="button"
                        className="btn btn-primary ss-save"
                        disabled={!hasLocation || saving || moving}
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

            <div className="ss-viewport" style={{
               flex: '1 1 0', minHeight: 0, minWidth: 0, width: '100%',
               overflow: fixed && zoom > 100 ? 'auto' : 'hidden',
               position: 'relative',
            }}>
               <div ref={viewerRef} style={{
                  width: '100%', height: '100%', maxWidth: fixed ? 'none' : '64rem',
                  margin: '0 auto', backgroundColor: 'white', transformOrigin: 'top left',
               }} />
            </div>
         </div>
      </dialog>
   )
}
