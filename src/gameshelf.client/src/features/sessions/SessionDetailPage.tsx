import { Link, useParams } from 'react-router-dom'
import { getErrorMessage, isNotFound } from '../../api/errors'
import Alert from '../../components/ui/Alert'
import { EditIcon } from '../../components/ui/Icons'
import PageSpinner from '../../components/ui/PageSpinner'
import { useSession } from './api'
import { formatWhen } from './formatWhen'
import SessionSignups from './SessionSignups'
import './SessionDetailPage.css'

export default function SessionDetailPage() {
  const { id } = useParams()
  const sessionId = Number(id)
  const { data: session, isLoading, error } = useSession(sessionId)

  if (isLoading) return <PageSpinner />
  if (!session) {
    const notFound = !Number.isInteger(sessionId) || isNotFound(error)
    return (
      <Alert variant={notFound ? 'warning' : 'danger'}>
        {notFound
          ? 'Deze spelavond bestaat niet (meer).'
          : `De spelavond kon niet geladen worden. ${getErrorMessage(error)}`}
        <div className="session-detail-page__back">
          <Link to="/sessions">Terug naar de spelavonden</Link>
        </div>
      </Alert>
    )
  }

  const free = session.capacity - session.registered

  return (
    <>
      <nav aria-label="Kruimelpad">
        <ol className="breadcrumb">
          <li>
            <Link to="/sessions">Spelavonden</Link>
          </li>
          <li aria-current="page">{session.title}</li>
        </ol>
      </nav>

      <div className="page-header">
        <h1>{session.title}</h1>
        <Link to={`/sessions/${session.id}/edit`} className="btn btn--outline-secondary">
          <EditIcon />
          Bewerken
        </Link>
      </div>

      {session.isCancelled && (
        <Alert variant="warning">Deze spelavond is geannuleerd en gaat niet door.</Alert>
      )}

      <dl className="details-list">
        <dt>Datum en tijd</dt>
        <dd>{formatWhen(session)}</dd>
        <dt>Plek</dt>
        <dd>{session.location}</dd>
        <dt>Bezetting</dt>
        <dd>
          {session.registered} van {session.capacity} plekken bezet
          {free > 0 ? `, nog ${free} vrij` : ', vol'}
        </dd>
      </dl>

      <SessionSignups session={session} />
    </>
  )
}
