import { useEffect, useState } from 'react'
import { format, parseISO } from 'date-fns'
import { nl } from 'date-fns/locale'
import { Link } from 'react-router-dom'
import Alert from '../../components/Alert'
import { PlusIcon } from '../../components/icons'
import type { Session } from './mocks'
import './SessionsPage.css'

// Bijv. 'woensdag 16 december · 19:30'; de tijd ontbreekt bij avonden zonder begintijd
function formatWhen(session: Session) {
  const day = format(parseISO(session.date), 'EEEE d MMMM', { locale: nl })
  return session.time ? `${day} · ${session.time}` : day
}

function SessionStatus({ session }: { session: Session }) {
  if (session.isCancelled) return <span className="badge badge--danger">Geannuleerd</span>
  const free = session.capacity - session.registered
  if (free <= 0) return <span className="badge badge--warning">Vol</span>
  return (
    <span className="badge badge--success">
      {free === 1 ? 'Nog 1 plek' : `Nog ${free} plekken`}
    </span>
  )
}

export default function SessionsPage() {
  const [sessions, setSessions] = useState<Session[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [today] = useState(() => format(new Date(), 'yyyy-MM-dd'))

  useEffect(() => {
    fetch('/api/sessions')
      .then((response) => {
        if (!response.ok) {
          throw new Error('Failed to fetch sessions')
        }

        return response.json()
      })
      .then((data: Session[]) => {
        setSessions(data)
      })
      .catch((error: Error) => {
        setError(error.message)
      })
      .finally(() => {
        setLoading(false)
      })
  }, [])

  if (loading) {
    return <p>Loading sessions...</p>
  }

  if (error) {
    return <p>Error: {error}</p>
  }

  // Komende avonden, ook de geannuleerde: wie zich had aangemeld moet zien dat het niet doorgaat
  const upcoming = sessions
    .filter((session) => session.date >= today)
    .sort(
      (a, b) =>
        a.date.localeCompare(b.date) || (a.time ?? '').localeCompare(b.time ?? '') || a.id - b.id,
    )

  return (
    <>
      <div className="page-header">
        <h1>Spelavonden</h1>
        <Link to="/sessions/new" className="btn btn--primary">
          <PlusIcon />
          Spelavond plannen
        </Link>
      </div>

      {upcoming.length === 0 ? (
        <Alert variant="neutral">Er staan geen spelavonden gepland.</Alert>
      ) : (
        <div className="table-scroll">
          <table className="table table--hover">
            <thead>
              <tr>
                <th scope="col">Spelavond</th>
                <th scope="col">Datum en tijd</th>
                <th scope="col">Plek</th>
                <th scope="col">Bezetting</th>
                <th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              {upcoming.map((session) => (
                <tr
                  key={session.id}
                  className={session.isCancelled ? 'sessions-page__row--cancelled' : undefined}
                >
                  <th scope="row">
                    <Link to={`/sessions/${session.id}`}>{session.title}</Link>
                  </th>
                  <td className="nowrap">{formatWhen(session)}</td>
                  <td>{session.location}</td>
                  <td className="nowrap">
                    {session.registered} van {session.capacity}
                  </td>
                  <td>
                    <SessionStatus session={session} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
