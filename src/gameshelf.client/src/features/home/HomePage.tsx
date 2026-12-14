import { useId, useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { api } from '../../api/client'
import { getErrorMessage } from '../../api/errors'
import Alert from '../../components/Alert'
import PageSpinner from '../../components/PageSpinner'
import { useMembers } from '../auth/api'
import { useAuth } from '../auth/useAuth'
import { useBoxes, useLoanRequests, useLoans } from '../lending/api'
import { daysUntilReturn, formatDate, toDateString } from '../lending/lendingRules'
import LoanDueText from '../lending/LoanDueText'
import { LoanStatusBadge } from '../lending/StatusBadges'
import '../lending/lending.css' // LoanDueText gebruikt .lending-danger
import type { Session } from '../sessions/mocks'
import { useOffers } from '../trading/api'
import './HomePage.css'

const MAX_ITEMS = 5

// shortcut: "binnenkort" is nog niet met het team afgesproken (#35), pas dit getal dan aan
const DUE_SOON_DAYS = 7

interface DashboardCardProps {
  title: string
  to: string
  linkLabel: string
  isLoading: boolean
  error: unknown
  emptyText: string
  children: ReactNode[]
}

// Eén blok op het dashboard: titel, link naar het overzicht en laad-, fout- of lege toestand
function DashboardCard(props: DashboardCardProps) {
  const headingId = useId()
  const { title, to, linkLabel, isLoading, error, emptyText, children } = props

  let content
  if (isLoading) content = <PageSpinner />
  else if (error) {
    content = (
      <div className="card__body">
        <Alert variant="danger">Dit konden we niet laden. {getErrorMessage(error)}</Alert>
      </div>
    )
  } else if (children.length === 0) {
    content = <div className="card__body text-small text-muted">{emptyText}</div>
  } else content = <ul className="home-card__list">{children.slice(0, MAX_ITEMS)}</ul>

  return (
    <section className="card" aria-labelledby={headingId}>
      <div className="home-card__header">
        <h2 id={headingId} className="home-card__title">
          {title}
        </h2>
        <Link to={to} className="text-small">
          {linkLabel}
        </Link>
      </div>
      {content}
    </section>
  )
}

// Eigenaar: Floris (zie docs/TAAKVERDELING.md)
export default function HomePage() {
  const { member } = useAuth()
  const boxes = useBoxes()
  const loanRequests = useLoanRequests()
  const { data: members } = useMembers()
  const offers = useOffers(member?.id)
  const loans = useLoans()
  // shortcut: sessions heeft nog geen eigen hook en de mock kent geen host of aanmeldingen,
  // dus dit toont alle komende avonden; filter op "eigen" zodra de sessie-API dat levert
  const sessions = useQuery({
    queryKey: ['sessions'],
    queryFn: async () => (await api.get<Session[]>('/sessions')).data,
  })

  const [today] = useState(() => toDateString(new Date()))
  const upcomingSessions = (sessions.data ?? [])
    .filter((session) => session.date >= today && !session.isCancelled)
    .sort((a, b) => a.date.localeCompare(b.date) || a.id - b.id)

  const userNames = new Map(members?.map((m) => [m.id, m.userName]))
  const myBoxes = new Map(
    boxes.data?.filter((box) => box.ownerId === member?.id).map((box) => [box.id, box]),
  )
  // Oudste aanvraag eerst: die wacht het langst op een antwoord
  const openRequests = (loanRequests.data ?? [])
    .filter((request) => request.status === 'Pending' && myBoxes.has(request.boxId))
    .sort((a, b) => a.createdOn.localeCompare(b.createdOn) || a.id - b.id)

  const boxesById = new Map(boxes.data?.map((box) => [box.id, box]))
  // Lopende leningen (geleend of uitgeleend) die te laat zijn of binnenkort terug moeten;
  // te laat bovenaan, daarna op inleverdatum
  const attentionLoans = (loans.data ?? [])
    .filter(
      (loan) =>
        !loan.returnedOn && (loan.isLate || daysUntilReturn(loan.returnDate) <= DUE_SOON_DAYS),
    )
    .sort(
      (a, b) =>
        Number(b.isLate) - Number(a.isLate) ||
        a.returnDate.localeCompare(b.returnDate) ||
        a.id - b.id,
    )

  // Alleen biedingen waar ik nog iets mee kan: op mijn verlanglijst, open en niet verlopen
  const receivedOffers = (offers.data ?? []).filter(
    (offer) => offer.wishlistItem.ownerId === member?.id && offer.isValid,
  )

  return (
    <>
      <div className="page-header">
        <h1>Welkom bij GameShelf{member && `, ${member.userName}`}</h1>
      </div>

      <div className="card-grid card-grid--wide">
        <DashboardCard
          title="Komende spelavonden"
          to="/sessions"
          linkLabel="Alle spelavonden"
          isLoading={sessions.isLoading}
          error={sessions.error}
          emptyText="Er staan geen spelavonden gepland."
        >
          {upcomingSessions.map((session) => (
            <li key={session.id} className="home-card__item">
              <Link to={`/sessions/${session.id}`} className="home-card__strong">
                {session.title}
              </Link>
              <div className="text-small text-muted">
                {formatDate(session.date)} · {session.location}
              </div>
            </li>
          ))}
        </DashboardCard>

        <DashboardCard
          title="Aanvragen voor mijn dozen"
          to="/lending/mine?tab=boxes"
          linkLabel="Beoordelen"
          isLoading={boxes.isLoading || loanRequests.isLoading}
          error={boxes.error ?? loanRequests.error}
          emptyText="Er wachten geen aanvragen op jouw antwoord."
        >
          {openRequests.map((request) => (
            <li key={request.id} className="home-card__item">
              <div>
                <span className="home-card__strong">
                  {userNames.get(request.requesterId) ?? '…'}
                </span>{' '}
                wil {myBoxes.get(request.boxId)?.game.title} lenen
              </div>
              <div className="text-small text-muted">
                Aangevraagd op {formatDate(request.createdOn)}
              </div>
            </li>
          ))}
        </DashboardCard>

        <DashboardCard
          title="Leningen die aandacht vragen"
          to="/lending/mine?tab=loans"
          linkLabel="Alle leningen"
          isLoading={boxes.isLoading || loans.isLoading}
          error={boxes.error ?? loans.error}
          emptyText={`Geen leningen die te laat zijn of binnen ${DUE_SOON_DAYS} dagen terug moeten.`}
        >
          {attentionLoans.map((loan) => {
            const box = boxesById.get(loan.boxId)
            const isLender = box?.ownerId === member?.id
            const otherId = isLender ? loan.borrowerId : box?.ownerId
            return (
              <li key={loan.id} className="home-card__item home-card__item--row">
                <div>
                  {box ? (
                    <Link to={`/catalogue/${box.game.id}`} className="home-card__strong">
                      {box.game.title}
                    </Link>
                  ) : (
                    <span className="home-card__strong">Doos niet meer op de uitleenlijst</span>
                  )}
                  <div className="text-small text-muted">
                    {isLender ? 'Uitgeleend aan' : 'Geleend van'}{' '}
                    {(otherId && userNames.get(otherId)) ?? '…'}, terug op{' '}
                    {formatDate(loan.returnDate)}
                  </div>
                  <LoanDueText loan={loan} />
                </div>
                <LoanStatusBadge loan={loan} />
              </li>
            )
          })}
        </DashboardCard>

        <DashboardCard
          title="Ontvangen biedingen"
          to="/offers"
          linkLabel="Alle biedingen"
          isLoading={offers.isLoading}
          error={offers.error}
          emptyText="Je hebt geen open biedingen."
        >
          {receivedOffers.map((offer) => (
            <li key={offer.id} className="home-card__item">
              <div>
                <span className="home-card__strong">{offer.offeredBy.userName}</span> biedt{' '}
                {offer.wishlistItem.game.title} aan voor {offer.askedGame.title}
              </div>
              <div className="text-small text-muted">
                Verstuurd op {formatDate(offer.createdOn)}
              </div>
            </li>
          ))}
        </DashboardCard>
      </div>
    </>
  )
}
