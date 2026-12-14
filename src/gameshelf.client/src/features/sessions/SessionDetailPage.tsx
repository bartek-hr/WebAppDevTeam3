import { useNavigate, useParams } from 'react-router-dom'
import { useSession } from './api'
import SessionSignups from './SessionSignups'
import './css/SessionDetailPage.css'

export default function SessionDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()

  // Een onbekend of ongeldig id geeft een 404 en daarmee "niet gevonden"
  const query = useSession(Number(id))
  const session = query.data
  const loading = query.isLoading
  const error = query.error ? 'Session not found' : null

  if (loading) {
    return <p>Loading session...</p>
  }

  if (error || !session) {
    return (
      <main>
        <h1>Session not found</h1>
        <p>{error ?? 'This session does not exist.'}</p>

        <button onClick={() => navigate('/sessions')}>
          Back to sessions
        </button>
      </main>
    )
  }

  return (
    <main>
      <button onClick={() => navigate('/sessions')}>
        &larr; Back to sessions
      </button>

      <h1>{session.title}</h1>

      <dl>
        <dt>Date</dt>
        <dd>{session.date}</dd>

        <dt>Location</dt>
        <dd>{session.location}</dd>

        <dt>Capacity</dt>
        <dd>{session.capacity}</dd>

        <dt>Registered</dt>
        <dd>{session.registered}</dd>

        <dt>Available places</dt>
        <dd>{session.capacity - session.registered}</dd>
      </dl>

      <button
        onClick={() => navigate(`/sessions/${session.id}/edit`)}
      >
        Edit session
      </button>

      <SessionSignups session={session} />
    </main>
  )
}