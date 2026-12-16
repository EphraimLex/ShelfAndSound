// Each strategy creates a fresh session. The provider owns no book state.
/**
 * @typedef {Object} PublicationReader
 * @property {boolean} fixed
 * @property {function(string=):Promise<void>} display
 * @property {function(number):Promise<void>} move
 * @property {function(number):void} setSize
 * @property {function():string|null} bookmark
 * @property {function():void} close
 */
const common = { width: '100%', height: '100%', allowScriptedContent: false }

export const reflowable = {
   accepts: layout => layout === 'reflowable',
   create(options) {
      const { book, host, size, visibleBookmark, alignBookmark } = options
      const rendition = book.renderTo(host, {
         ...common, manager: 'continuous', flow: 'scrolled', spread: 'none',
      })
      return createSession(options, rendition, {
         fixed: false, initialSize: size,
         setSize: percent => rendition.themes.fontSize(percent + '%'),
         visible: visibleBookmark, align: alignBookmark,
      })
   },
}

export const fixedLayout = {
   accepts: layout => layout === 'pre-paginated',
   create(options) {
      const { book, host } = options
      const spread = book.packaging.metadata.spread
      const rendition = book.renderTo(host, {
         ...common, manager: 'default', flow: 'paginated', layout: 'pre-paginated',
         spread: spread === 'none' ? 'none' : 'auto', minSpreadWidth: 900,
      })
      const viewport = host.parentElement
      // In one-page mode a left/right spine hint can leave all spare
      // space on one side. Measure the rendered page inside its frame.
      let pending = 0
      let closed = false
      let adjusted = null
      function restoreAlignment() {
         if (!adjusted) return
         adjusted.element.style.translate = adjusted.previous
         adjusted.frame.style.clipPath = adjusted.previousClip
         adjusted = null
      }
      function alignPortrait() {
         pending = 0
         restoreAlignment()
         if (closed || options.signal.aborted ||
             viewport.clientWidth >= viewport.clientHeight ||
             rendition.manager?.layout?.divisor === 2) return
         const frames = Array.from(host.querySelectorAll('iframe'))
            .filter(frame => frame.clientWidth > 0 && frame.clientHeight > 0)
         if (frames.length !== 1) return
         const frame = frames[0]
         const body = frame.contentDocument?.body
         if (!body || body.style.translate) return
         const page = body.getBoundingClientRect()
         const spare = frame.clientWidth - page.width
         if (page.width <= 0 || spare < 1) return
         const margin = spare / 2
         const shift = margin - page.left
         adjusted = {
            element: body, previous: body.style.translate,
            frame, previousClip: frame.style.clipPath,
         }
         // Artwork spanning facing pages can extend beyond one page.
         // Clip only the single-page frame, before the outer zoom transform.
         frame.style.clipPath = 'inset(0px ' + margin + 'px)'
         if (Math.abs(shift) >= 0.5) body.style.translate = shift + 'px 0'
      }
      function scheduleAlignment() {
         if (closed || options.signal.aborted || pending ||
             typeof requestAnimationFrame === 'undefined') return
         pending = requestAnimationFrame(alignPortrait)
      }
      for (const event of ['rendered', 'resized', 'relocated']) {
         rendition.on(event, scheduleAlignment)
      }
      let scale = 1
      function center() {
         scheduleAlignment()
         // Keep both edges reachable by centring the scroll position.
         const left = Math.max(0, (viewport.scrollWidth - viewport.clientWidth) / 2)
         viewport.scrollTo(scale > 1 ? left : 0, viewport.scrollTop || 0)
      }
      const observer = typeof ResizeObserver === 'undefined' ? null :
         new ResizeObserver(() => {
            scheduleAlignment()
            if (scale > 1 && !options.signal.aborted) center()
         })
      observer?.observe(viewport)
      function startPage() {
         viewport.scrollTop = 0
         center()
      }
      const session = createSession(options, rendition, {
         fixed: true, initialSize: 100, afterMove: startPage,
         setSize(percent) {
            const previousScale = scale
            const middle = ((viewport.scrollTop || 0) + viewport.clientHeight / 2) / previousScale
            scale = percent / 100
            host.style.transform = 'scale(' + scale + ')'
            // Preserve the vertical reading position when already zoomed.
            viewport.scrollTop = previousScale > 1 && scale > 1
               ? Math.max(0, middle * scale - viewport.clientHeight / 2) : 0
            center()
         },
      })
      return {
         ...session,
         close() {
            closed = true
            if (pending) cancelAnimationFrame(pending)
            restoreAlignment()
            observer?.disconnect()
            session.close()
         },
      }
   },
}

function createSession({ book, host, signal, onLocation }, rendition,
   { fixed, setSize, initialSize, visible, align, afterMove }) {
   let cfi = null
   setSize(initialSize)
   rendition.on('relocated', loc => {
      if (signal.aborted || !loc?.start) return
      cfi = loc.start.cfi || null
      onLocation({
         ready: !!cfi, first: loc.atStart, last: loc.atEnd,
         start: loc.start.index + 1, end: (loc.end?.index ?? loc.start.index) + 1,
         total: book.spine.length ?? book.spine.spineItems.length,
      })
   })
   /** @type {PublicationReader} */
   const reader = {
      fixed, setSize,
      async display(location) {
         await rendition.display(location || undefined)
         if (align && location && !signal.aborted)
            await align(rendition, location, signal)
      },
      async move(direction) {
         if (direction > 0) await rendition.next()
         else await rendition.prev()
         if (!signal.aborted) afterMove?.()
      },
      bookmark() {
         return visible?.(rendition) || cfi
      },
      close() {
         host.style.transform = ''
         book.destroy()
      },
   }
   return reader
}

export function createReaderFactory(engine, strategies) {
   return {
      createBook: () => engine(),
      createReader(options) {
         const layout = options.book.packaging.metadata.layout || 'reflowable'
         const handler = strategies.find(entry => entry.accepts(layout))
         if (!handler) throw new Error('Unsupported publication layout: ' + layout)
         return handler.create(options)
      },
   }
}
