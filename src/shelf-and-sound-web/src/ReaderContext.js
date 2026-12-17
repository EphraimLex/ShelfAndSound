import { createContext } from 'react'
import ePub from 'epubjs'
import { createReaderFactory, fixedLayout, reflowable } from './publicationReaders.js'

export const defaultFactory = createReaderFactory(ePub, [fixedLayout, reflowable])
export const ReaderContext = createContext(defaultFactory)
