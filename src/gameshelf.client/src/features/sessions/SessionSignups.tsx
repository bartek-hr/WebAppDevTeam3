import { useState } from 'react'
import { format } from 'date-fns'
import { Link } from 'react-router-dom'
import { getErrorMessage } from '../../api/errors'
import Alert from '../../components/ui/Alert'
import PageSpinner from '../../components/ui/PageSpinner'
import type { Signup } from '../../types'
import { useMembers } from '../auth/api'
import { useAuth } from '../auth/useAuth'
import { useCancelSignup, useSignUp, useSignups } from './api'
import type { Session } from './mocks'
import './SessionSignups.css'

interface SignupListProps {
  signups: Signup[]
  userNames: Map<string, string>
  myId?: string
}

// Numbered in order of signing up; on the waiting list the number is your position
function SignupList({ signups, userNames, myId }: SignupListProps) {
  return (
    <ol className="session-signups__list">
      {signups.map((signup) => (
        <li key={signup.id}>
          <Link to={`/members/${signup.memberId}`}>{userNames.get(signup.memberId) ?? '…'}</Link>
          {signup.memberId === myId && ' (jij)'}
        </li>
      ))}
    </ol>
  )
}

// Confirmed players, the waiting list, your own spot and the button to sign up or cancel
export default function SessionSignups({ session }: { session: Session }) {
  const { member } = useAuth()
  const signups = useSignups(session.id)
  const { data: members } = useMembers()
  const signUp = useSignUp()
  const cancelSignup = useCancelSignup()
  const [today] = useState(() => format(new Date(), 'yyyy-MM-dd'))

  if (signups.isLoading) return <PageSpinner />
  if (signups.isError) {
    return (
      <Alert variant="danger">
        De aanmeldingen konden niet geladen worden. {getErrorMessage(signups.error)}
      </Alert>
    )
  }

  const userNames = new Map(members?.map((m) => [m.id, m.userName]))
  const confirmed = (signups.data ?? []).filter((signup) => signup.isConfirmed)
  const waiting = (signups.data ?? []).filter((signup) => !signup.isConfirmed)
  const mine = signups.data?.find((signup) => signup.memberId === member?.id)
  const isFull = confirmed.length >= session.capacity
  // Signing up is no longer possible for a cancelled game night or one that has already taken place
  const canSignUp = !mine && !session.isCancelled && session.date >= today
  const isBusy = signUp.isPending || cancelSignup.isPending
  const error = signUp.error ?? cancelSignup.error

  return (
    <section className="session-signups" aria-labelledby="session-signups-title">
      <h2 id="session-signups-title">Aanmeldingen</h2>

      {mine && (
        <Alert variant={mine.isConfirmed ? 'success' : 'info'}>
          {mine.isConfirmed
            ? 'Je hebt een bevestigde plek.'
            : `Je staat op plek ${waiting.indexOf(mine) + 1} van de wachtlijst.`}
        </Alert>
      )}

      <div className="cluster session-signups__actions">
        {canSignUp && (
          <button
            type="button"
            className="btn btn--primary"
            disabled={isBusy}
            onClick={() => signUp.mutate(session.id)}
          >
            {isFull ? 'Op de wachtlijst zetten' : 'Aanmelden'}
          </button>
        )}
        {mine && (
          <button
            type="button"
            className="btn btn--outline-danger"
            disabled={isBusy}
            onClick={() => cancelSignup.mutate(session.id)}
          >
            Afmelden
          </button>
        )}
      </div>
      {error && <Alert variant="danger">{getErrorMessage(error)}</Alert>}

      <h3>
        Bevestigde spelers ({confirmed.length} van {session.capacity})
      </h3>
      {confirmed.length === 0 ? (
        <p className="text-muted">Nog niemand aangemeld.</p>
      ) : (
        <SignupList signups={confirmed} userNames={userNames} myId={member?.id} />
      )}

      <h3>Wachtlijst ({waiting.length})</h3>
      {waiting.length === 0 ? (
        <p className="text-muted">Er staat niemand op de wachtlijst.</p>
      ) : (
        <SignupList signups={waiting} userNames={userNames} myId={member?.id} />
      )}
    </section>
  )
}
