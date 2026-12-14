import { format, parseISO } from 'date-fns'
import { useState } from 'react'
import { getErrorMessage } from '../../api/errors'
import Alert from '../../components/ui/Alert'
import IconButton from '../../components/ui/IconButton'
import { CheckIcon, XIcon } from '../../components/ui/Icons'
import PageSpinner from '../../components/ui/PageSpinner'
import type { Game, Member, OfferStatus } from '../../types'
import { useAuth } from '../auth/useAuth'
import GameQuickViewModal from '../catalogue/GameQuickViewModal'
import MemberQuickViewModal from '../members/MemberQuickViewModal'
import {
  useAcceptOffer,
  useCancelOffer,
  useOffers,
  useRejectOffer,
  type OfferOverview,
} from './api'
import { offerValidUntil } from './tradingRules'
import './MyOffersPage.css'

type Direction = 'received' | 'sent'

const statuses: Record<OfferStatus, { label: string; variant: string }> = {
  Open: { label: 'Open', variant: 'primary' },
  Accepted: { label: 'Geaccepteerd', variant: 'success' },
  Rejected: { label: 'Afgewezen', variant: 'danger' },
  Cancelled: { label: 'Geannuleerd', variant: 'secondary' },
}

const sections: Record<Direction, { title: string; empty: string }> = {
  received: {
    title: 'Ontvangen biedingen',
    empty: 'Je hebt nog geen biedingen ontvangen.',
  },
  sent: {
    title: 'Verstuurde biedingen',
    empty: 'Je hebt nog geen biedingen verstuurd.',
  },
}

// Een open bod is geldig of verlopen
function validityOf(offer: OfferOverview) {
  return offer.isValid
    ? { state: 'valid', label: 'Geldig' }
    : { state: 'expired', label: 'Verlopen' }
}

type QuickView = { kind: 'game'; game: Game } | { kind: 'member'; member: Member }

interface QuickViewHandlers {
  onShowGame: (game: Game) => void
  onShowMember: (member: Member) => void
}

function TradeSide({
  label,
  game,
  incoming,
  fulfilled = false,
  onShowGame,
}: {
  label: string
  game: Game
  incoming: boolean
  fulfilled?: boolean
  onShowGame: (game: Game) => void
}) {
  return (
    <div className={`my-offers__side my-offers__side--${incoming ? 'in' : 'out'}`}>
      <dt className="visually-hidden">{label}</dt>
      <dd>
        <button
          type="button"
          className="btn btn--link my-offers__game"
          onClick={() => onShowGame(game)}
        >
          {game.title}
        </button>
        {fulfilled && <span className="badge badge--success">Vervuld</span>}
      </dd>
    </div>
  )
}

function OfferRow({
  offer,
  direction,
  onShowGame,
  onShowMember,
}: { offer: OfferOverview; direction: Direction } & QuickViewHandlers) {
  const received = direction === 'received'
  const status = statuses[offer.status]
  const counterparty = received ? offer.offeredBy : offer.owner
  const validity = validityOf(offer)
  const validUntil = offerValidUntil(offer.createdOn)

  const accept = useAcceptOffer()
  const reject = useRejectOffer()
  const cancel = useCancelOffer()
  const isBusy = accept.isPending || reject.isPending || cancel.isPending
  const actionError = accept.error ?? reject.error ?? cancel.error
  const acceptBlockReason = offer.wishlistItem.isFulfilled
    ? 'Dit verlanglijstitem is al vervuld.'
    : !offer.isValid
      ? 'Een verlopen bod kan niet worden geaccepteerd.'
      : null
  const acceptHintId = `offer-${offer.id}-accept-reason`

  return (
    <article className="my-offers__offer">
      <header className="my-offers__party">
        <h3 className="my-offers__party-name">
          <span className="visually-hidden">{received ? 'Bod van ' : 'Bod aan '}</span>
          <button
            type="button"
            className="btn btn--link my-offers__member"
            onClick={() => onShowMember(counterparty)}
          >
            {counterparty.userName}
          </button>
        </h3>
        <span className={`badge badge--${status.variant}`}>{status.label}</span>
      </header>

      {/* Het verlanglijstitem staat altijd eerst; blauw is wat jij krijgt */}
      <dl className="my-offers__exchange">
        <TradeSide
          label={received ? 'Je ontvangt' : 'Je biedt aan'}
          game={offer.wishlistItem.game}
          incoming={received}
          fulfilled={offer.wishlistItem.isFulfilled}
          onShowGame={onShowGame}
        />
        <TradeSide
          label={received ? 'Je geeft terug' : 'Je vraagt terug'}
          game={offer.askedGame}
          incoming={!received}
          onShowGame={onShowGame}
        />
      </dl>

      <div className="my-offers__terms">
        {offer.status === 'Open' ? (
          <>
            <span className={`my-offers__state my-offers__state--${validity.state}`}>
              {validity.label}
            </span>{' '}
            t/m{' '}
            <time dateTime={format(validUntil, 'yyyy-MM-dd')}>
              {format(validUntil, 'dd-MM-yyyy')}
            </time>
          </>
        ) : (
          <>
            Verstuurd{' '}
            <time dateTime={offer.createdOn}>
              {format(parseISO(offer.createdOn), 'dd-MM-yyyy')}
            </time>
          </>
        )}
      </div>

      <div className="my-offers__actions">
        {offer.status === 'Open' &&
          (received ? (
            <>
              {/* Een uitgeschakelde knop krijgt geen hover; de tooltip met de reden zit daarom op de span */}
              <span data-tooltip={acceptBlockReason ?? undefined}>
                <IconButton
                  icon={<CheckIcon />}
                  tooltip="Accepteren"
                  label={accept.isPending ? 'Bezig met accepteren…' : 'Accepteren'}
                  variant="outline-success"
                  disabled={isBusy || acceptBlockReason !== null}
                  aria-describedby={acceptBlockReason ? acceptHintId : undefined}
                  onClick={() => {
                    reject.reset()
                    accept.mutate(offer.id)
                  }}
                />
              </span>
              <IconButton
                icon={<XIcon />}
                tooltip="Afwijzen"
                label={reject.isPending ? 'Bezig met afwijzen…' : 'Afwijzen'}
                variant="outline-danger"
                disabled={isBusy}
                onClick={() => {
                  accept.reset()
                  reject.mutate(offer.id)
                }}
              />
              {acceptBlockReason && (
                <span id={acceptHintId} className="visually-hidden">
                  {acceptBlockReason}
                </span>
              )}
            </>
          ) : (
            <IconButton
              icon={<XIcon />}
              tooltip="Annuleren"
              label={cancel.isPending ? 'Bezig met annuleren…' : 'Annuleren'}
              variant="outline-secondary"
              disabled={isBusy}
              onClick={() => cancel.mutate(offer.id)}
            />
          ))}
      </div>

      {actionError && (
        <Alert variant="danger" className="my-offers__error">
          {getErrorMessage(actionError)}
        </Alert>
      )}
    </article>
  )
}

function OfferSection({
  offers,
  direction,
  ...handlers
}: { offers: OfferOverview[]; direction: Direction } & QuickViewHandlers) {
  const section = sections[direction]
  const headingId = `${direction}-heading`

  return (
    <section className="my-offers__section" aria-labelledby={headingId}>
      <div className="my-offers__section-head">
        <h2 id={headingId} className="my-offers__section-title">
          {section.title} <span className="my-offers__count">({offers.length})</span>
        </h2>
      </div>
      {offers.length === 0 ? (
        <Alert variant="neutral">{section.empty}</Alert>
      ) : (
        <ul className="my-offers__ledger">
          {offers.map((offer) => (
            <li key={offer.id}>
              <OfferRow offer={offer} direction={direction} {...handlers} />
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

export default function MyOffersPage() {
  const { member } = useAuth()
  const { data: offers = [], isPending, isError, error, refetch } = useOffers(member?.id)
  const [quickView, setQuickView] = useState<QuickView | null>(null)
  const handlers: QuickViewHandlers = {
    onShowGame: (game) => setQuickView({ kind: 'game', game }),
    onShowMember: (member) => setQuickView({ kind: 'member', member }),
  }

  return (
    <div className="my-offers">
      <div className="page-header my-offers__header">
        <h1>Mijn biedingen</h1>
      </div>
      {isPending ? (
        <PageSpinner />
      ) : isError ? (
        <Alert variant="danger">
          {getErrorMessage(error)}{' '}
          <button
            type="button"
            className="btn btn--outline-danger btn--sm"
            onClick={() => void refetch()}
          >
            Opnieuw proberen
          </button>
        </Alert>
      ) : (
        <>
          <OfferSection
            offers={offers.filter((offer) => offer.wishlistItem.ownerId === member?.id)}
            direction="received"
            {...handlers}
          />
          <OfferSection
            offers={offers.filter((offer) => offer.offeredById === member?.id)}
            direction="sent"
            {...handlers}
          />
        </>
      )}
      {quickView?.kind === 'game' && (
        <GameQuickViewModal game={quickView.game} onClose={() => setQuickView(null)} />
      )}
      {quickView?.kind === 'member' && (
        <MemberQuickViewModal member={quickView.member} onClose={() => setQuickView(null)} />
      )}
    </div>
  )
}
