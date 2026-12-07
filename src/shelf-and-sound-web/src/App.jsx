import { useEffect, useState } from 'react'
import ReaderAccount from './ReaderAccount.jsx'

function App() {
   // null means the request is loading. An empty array means it succeeded
   // and there are currently no books in the catalogue.
   const [books, setBooks] = useState(null)
   const [error, setError] = useState('')

   useEffect(() => {
      const controller = new AbortController()

      async function loadBooks() {
         try {
            // Vite forwards this request to the ASP.NET Core API.
            const response = await fetch('/api/books', {
               signal: controller.signal,
            })

            if (!response.ok) {
               throw new Error(`The API returned HTTP ${response.status}`)
            }

            const catalogue = await response.json()
            setBooks(catalogue)
         } catch (error) {
            if (error.name !== 'AbortError') {
               setError('Could not load the catalogue. Please try again.')
            }
         }
      }

      loadBooks()
      return () => controller.abort()
   }, [])

   return (
      <main className="container py-4">
         <h1>Shelf &amp; Sound</h1>

         <ReaderAccount />

         <h2 className="h4 mt-4">Catalogue</h2>

         {error && <p role="alert">{error}</p>}
         {!error && books === null && <p>Loading books…</p>}
         {books?.length === 0 && <p>No books in the catalogue yet.</p>}

         {books?.length > 0 && (
            <ul className="list-group">
               {books.map((book) => (
                  <li key={book.id} className="list-group-item">
                     <strong>{book.title}</strong>
                     <span className="d-block">{book.author}</span>
                  </li>
               ))}
            </ul>
         )}
      </main>
   )
}

export default App