import { useState } from 'react'
import Alert from '../../../components/ui/Alert'
import { LogoutIcon, CheckIcon, XIcon } from '../../../components/ui/Icons'
import { Link } from 'react-router-dom'
import { getErrorMessage } from '../../../api/errors'
import PageSpinner from '../../../components/ui/PageSpinner'
import type { Box, Loan, LoanRequest } from '../../../types'
import { formatEdition } from '../../../utils/format'
import { useMembers } from '../../auth/api'
import { useAuth } from '../../auth/useAuth'
import { useApproveRequest, useBoxes, useLoanRequests, useLoans, useRejectRequest } from '../api'
import { formatDate, isLoanStarted } from '../lendingRules'
import StartLoanModal from '../modals/StartLoanModal'
import { BoxAvailabilityBadge, RequestStatusBadge } from '../components/StatusBadges'

interface IncomingRequestProps {
  box: Box
  request: LoanRequest
  userName?: string
  canStartLoan: boolean
}

// Een aanvraag op mijn doos; zolang hij in afwachting is kan ik hem goedkeuren of afwijzen
function IncomingRequest({ box, request, userName, canStartLoan }: IncomingRequestProps) {
  const approve = useApproveRequest()
  const reject = useRejectRequest()
  const [isStartingLoan, setIsStartingLoan] = useState(false)
  const isBusy = approve.isPending || reject.isPending
  const error = approve.error ?? reject.error

  return (
    <li className="lending-list__item">
      <div className="lending-row">
        <div>
          <div className="lending-strong">{userName ?? '…'}</div>
          <div className="text-small text-muted">
            Aangevraagd op {formatDate(request.createdOn)}
          </div>
        </div>
        <RequestStatusBadge status={request.status} />
      </div>
      {request.status === 'Pending' && (
        <div className="cluster lending-space-top">
          <button
            type="button"
            className="btn btn--success btn--sm"

            disabled={isBusy}
            onClick={() => approve.mutate(request.id)}
          >
            <CheckIcon />
            {approve.isPending ? 'Bezig met goedkeuren…' : 'Goedkeuren'}
          </button>
          <button
            type="button"
            className="btn btn--outline-danger btn--sm"

            disabled={isBusy}
            onClick={() => reject.mutate(request.id)}
          >
            <XIcon />
            {reject.isPending ? 'Bezig met afwijzen…' : 'Afwijzen'}
          </button>
        </div>
      )}
      {canStartLoan && (
        <>
          <button
            type="button"
            className="btn btn--primary btn--sm lending-space-top"
            onClick={() => setIsStartingLoan(true)}
          >
            <LogoutIcon />
            Lening starten
          </button>
          <div className="text-small text-muted lending-hint">
            Start de lening zodra je de doos op de clubavond hebt overgedragen
          </div>
        </>
      )}
      {error && (
        <Alert variant="danger" className="text-small lending-space-top">
          {getErrorMessage(error)}
        </Alert>
      )}

      {isStartingLoan && (
        <StartLoanModal
          box={box}
          request={request}
          borrowerName={userName}
          onClose={() => setIsStartingLoan(false)}
        />
      )}
    </li>
  )
}

interface BoxRequestsCardProps {
  box: Box
  requests: LoanRequest[]
  loans: Loan[]
  userNames: Map<string, string>
}

function BoxRequestsCard({ box, requests, loans, userNames }: BoxRequestsCardProps) {
  return (
    <div className="card lending-box-card">
      <div className="lending-box-card__header">
        <div>
          <h2 className="lending-box-card__title">
            <Link to={`/catalogue/${box.game.id}`}>{box.game.title}</Link>
          </h2>
          <div className="text-small text-muted">{formatEdition(box.game)}</div>
        </div>
        <BoxAvailabilityBadge isOnLoan={box.isOnLoan} />
      </div>
      {requests.length === 0 ? (
        <div className="card__body text-small text-muted">Nog geen aanvragen</div>
      ) : (
        <ul className="lending-list lending-list--flush">
          {requests.map((request) => (
            <IncomingRequest
              key={request.id}
              box={box}
              request={request}
              userName={userNames.get(request.requesterId)}
              canStartLoan={
                request.status === 'Approved' && !box.isOnLoan && !isLoanStarted(request, loans)
              }
            />
          ))}
        </ul>
      )}
    </div>
  )
}

export default function MyBoxesTab() {
  const { member } = useAuth()
  const boxes = useBoxes()
  const loanRequests = useLoanRequests()
  const loans = useLoans()
  const { data: members } = useMembers()

  if (boxes.isLoading || loanRequests.isLoading || loans.isLoading) return <PageSpinner />
  if (boxes.isError || loanRequests.isError || loans.isError) {
    return (
      <Alert variant="danger">
        Je dozen konden niet geladen worden.{' '}
        {getErrorMessage(boxes.error ?? loanRequests.error ?? loans.error)}
      </Alert>
    )
  }

  const userNames = new Map(members?.map((m) => [m.id, m.userName]))
  const myBoxes = (boxes.data ?? [])
    .filter((box) => box.ownerId === member?.id)
    .sort((a, b) => a.game.title.localeCompare(b.game.title, 'nl') || a.id - b.id)

  if (myBoxes.length === 0) {
    return (
      <Alert variant="neutral">
        Je biedt nog geen dozen aan. <Link to="/lending">Naar de uitleenlijst</Link>
      </Alert>
    )
  }

  // Per doos de oudste aanvraag eerst, in volgorde van binnenkomst
  const requestsFor = (boxId: number) =>
    (loanRequests.data ?? [])
      .filter((r) => r.boxId === boxId)
      .sort((a, b) => a.createdOn.localeCompare(b.createdOn) || a.id - b.id)

  return (
    <>
      {myBoxes.map((box) => (
        <BoxRequestsCard
          key={box.id}
          box={box}
          requests={requestsFor(box.id)}
          loans={loans.data ?? []}
          userNames={userNames}
        />
      ))}
    </>
  )
}
