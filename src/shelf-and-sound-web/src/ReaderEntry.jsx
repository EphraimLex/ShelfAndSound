import EpubReader from './EpubReader.jsx'
import { ReaderProvider } from './ReaderProvider.jsx'

export default function ReaderEntry({ loan, onBack }) {
   return (
      <ReaderProvider>
         <EpubReader loan={loan} onBack={onBack} />
      </ReaderProvider>
   )
}
