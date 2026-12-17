import { defaultFactory, ReaderContext } from './ReaderContext.js'

export function ReaderProvider({ factory = defaultFactory, children }) {
   return <ReaderContext.Provider value={factory}>{children}</ReaderContext.Provider>
}
