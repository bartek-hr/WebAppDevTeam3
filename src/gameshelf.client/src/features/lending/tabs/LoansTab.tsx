import { useState } from 'react'
import Alert from '../../../components/ui/Alert'
import { CalendarPlusIcon } from '../../../components/ui/Icons'
import { Link } from 'react-router-dom'
import { getErrorMessage } from '../../../api/errors'
import PageSpinner from '../../../components/ui/PageSpinner'
import type { Box, Loan } from '../../../types'
import { useMembers } from '../../auth/api'
import { useAuth } from '../../auth/useAuth'
import { useBoxes, useLoans } from '../api'
import ExtendLoanModal from '../modals/ExtendLoanModal'
import { formatDate, getExtendBlockReason } from '../lendingRules'
import LoanDueText from '../components/LoanDueText'
import ReturnLoanButton from '../components/ReturnLoanButton'
import { LoanStatusBadge } from '../components/StatusBadges'

interface ExtendLoanButtonProps {
  loan: Loan
  box?: Box
}

// Extending is possible once and not when already late; otherwise the reason is below the button
function ExtendLoanButton({ loan, box }: ExtendLoanButtonProps) {
  const [isExtending, setIsExtending] = useState(false)
  const blockReason = getExtendBlockReason(loan)

  return (
    <>
      <button
        type="button"
        className="btn btn--outline-primary btn--sm lending-space-top"

        disabled={!!blockReason}
        onClick={() => setIsExtending(true)}
      >
        <CalendarPlusIcon />
        Verlengen
      </button>
      {blockReason && <div className="text-small text-muted lending-hint">{blockReason}</div>}

      {isExtending && (
        <ExtendLoanModal loan={loan} box={box} onClose={() => setIsExtending(false)} />
      )}
    </>
  )
}

interface LoanItemProps {
  loan: Loan
  box?: Box
  isLender: boolean
  otherName?: string
}

function LoanItem({ loan, box, isLender, otherName }: LoanItemProps) {
  return (
    <li className="lending-list__item">
      <div className="lending-row">
        <div>
          {box ? (
            <Link to={`/catalogue/${box.game.id}`} className="lending-strong">
              {box.game.title}
            </Link>
          ) : (
            <span className="lending-strong">Doos niet meer op de uitleenlijst</span>
          )}
          <div className="text-small">
            {isLender ? 'Geleend door' : 'Eigenaar'}: {otherName ?? '…'}
          </div>
          <div className="text-small text-muted">
            Van {formatDate(loan.startDate)} tot {formatDate(loan.returnDate)}
          </div>
          <LoanDueText loan={loan} />
        </div>
        <LoanStatusBadge loan={loan} />
      </div>
      {!isLender && !loan.returnedOn && <ExtendLoanButton loan={loan} box={box} />}
      {isLender && !loan.returnedOn && (
        <ReturnLoanButton loan={loan} box={box} borrowerName={otherName} />
      )}
    </li>
  )
}

// Active loans first with the late ones at the top, the returned ones after that
const byUrgency = (a: Loan, b: Loan) =>
  Number(!!a.returnedOn) - Number(!!b.returnedOn) ||
  Number(b.isLate) - Number(a.isLate) ||
  a.returnDate.localeCompare(b.returnDate) ||
  a.id - b.id

interface LoanSectionProps {
  id: string
  title: string
  emptyText: string
  loans: Loan[]
  isLender: boolean
  boxesById: Map<number, Box>
  userNames: Map<string, string>
}

function LoanSection({
  id,
  title,
  emptyText,
  loans,
  isLender,
  boxesById,
  userNames,
}: LoanSectionProps) {
  return (
    <section className="lending-section" aria-labelledby={id}>
      <h2 className="lending-section__title" id={id}>
        {title}
      </h2>
      {loans.length === 0 ? (
        <Alert variant="neutral">{emptyText}</Alert>
      ) : (
        <ul className="lending-list">
          {loans.map((loan) => {
            const box = boxesById.get(loan.boxId)
            const otherId = isLender ? loan.borrowerId : box?.ownerId
            return (
              <LoanItem
                key={loan.id}
                loan={loan}
                box={box}
                isLender={isLender}
                otherName={otherId && userNames.get(otherId)}
              />
            )
          })}
        </ul>
      )}
    </section>
  )
}

export default function LoansTab() {
  const { member } = useAuth()
  const boxes = useBoxes()
  const loans = useLoans()
  const { data: members } = useMembers()

  if (boxes.isLoading || loans.isLoading) return <PageSpinner />
  if (boxes.isError || loans.isError) {
    return (
      <Alert variant="danger">
        Je leningen konden niet geladen worden. {getErrorMessage(boxes.error ?? loans.error)}
      </Alert>
    )
  }

  const userNames = new Map(members?.map((m) => [m.id, m.userName]))
  const boxesById = new Map(boxes.data?.map((box) => [box.id, box]))
  const sortedLoans = [...(loans.data ?? [])].sort(byUrgency)
  const lent = sortedLoans.filter((loan) => boxesById.get(loan.boxId)?.ownerId === member?.id)
  const borrowed = sortedLoans.filter((loan) => loan.borrowerId === member?.id)

  return (
    <>
      <LoanSection
        id="loans-lent"
        title="Uitgeleend"
        emptyText="Je hebt nog geen dozen uitgeleend."
        loans={lent}
        isLender
        boxesById={boxesById}
        userNames={userNames}
      />
      <LoanSection
        id="loans-borrowed"
        title="Geleend"
        emptyText="Je hebt nog geen dozen geleend."
        loans={borrowed}
        isLender={false}
        boxesById={boxesById}
        userNames={userNames}
      />
    </>
  )
}
