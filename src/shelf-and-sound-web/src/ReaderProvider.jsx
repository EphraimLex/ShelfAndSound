import { createContext } from 'react'
import ePub from 'epubjs'
import { createReaderFactory, fixedLayout, reflowable } from './publicationReaders.js'

const defaultFactory = createReaderFactory(ePub, [fixedLayout, reflowable])
export const ReaderContext = createContext(defaultFactory)

export function ReaderProvider({ factory = defaultFactory, children }) {
   return <ReaderContext.Provider value={factory}>{children}</ReaderContext.Provider>
}
