import { format, parseISO } from 'date-fns'
import { Link } from 'react-router-dom'
import { getErrorMessage } from '../../api/errors'
import Alert from '../../components/ui/Alert'
import { CheckIcon, XIcon } from '../../components/ui/Icons'
import PageSpinner from '../../components/ui/PageSpinner'
import type { Game, OfferStatus } from '../../types'
import { formatEdition } from '../../utils/format'
import { useAuth } from '../auth/useAuth'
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

// Open biedingen zijn geldig of verlopen; de andere statussen zijn afgesloten
function validityOf(offer: OfferOverview) {
  if (offer.status !== 'Open') return { state: 'closed', label: 'Afgesloten' }
  return offer.isValid
    ? { state: 'valid', label: 'Geldig' }
    : { state: 'expired', label: 'Verlopen' }
}

function TradeSide({
  label,
  game,
  incoming,
  fulfilled = false,
}: {
  label: string
  game: Game
  incoming: boolean
  fulfilled?: boolean
}) {
  return (
    <div className={`my-offers__side my-offers__side--${incoming ? 'in' : 'out'}`}>
      <dt>{label}</dt>
      <dd>
        <span className="my-offers__game-line">
          <Link to={`/catalogue/${game.id}`} className="my-offers__game">
            {game.title}
          </Link>
          {fulfilled && <span className="badge badge--success">Vervuld</span>}
        </span>
        <span className="my-offers__edition">{formatEdition(game)}</span>
      </dd>
    </div>
  )
}

function OfferRow({ offer, direction }: { offer: OfferOverview; direction: Direction }) {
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
          {received ? 'Bod van ' : 'Bod aan '}
          <Link to={`/members/${counterparty.id}`}>{counterparty.userName}</Link>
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
        />
        <TradeSide
          label={received ? 'Je geeft terug' : 'Je vraagt terug'}
          game={offer.askedGame}
          incoming={!received}
        />
      </dl>

      <div className="my-offers__terms">
        <div className="my-offers__validity">
          <span className={`my-offers__state my-offers__state--${validity.state}`}>
            {validity.label}
          </span>
          <span className="my-offers__until">
            t/m{' '}
            <time dateTime={format(validUntil, 'yyyy-MM-dd')}>
              {format(validUntil, 'dd-MM-yyyy')}
            </time>
          </span>
        </div>
        <div className="my-offers__sent-on">
          Verstuurd{' '}
          <time dateTime={offer.createdOn}>{format(parseISO(offer.createdOn), 'dd-MM-yyyy')}</time>
        </div>
      </div>

      {(offer.status === 'Open' || actionError) && (
        <div className="my-offers__actions">
          {offer.status === 'Open' &&
            (received ? (
              <div className="my-offers__action-row">
                <button
                  type="button"
                  className="btn btn--success btn--sm"
                  disabled={isBusy || acceptBlockReason !== null}
                  aria-describedby={acceptBlockReason ? acceptHintId : undefined}
                  onClick={() => {
                    reject.reset()
                    accept.mutate(offer.id)
                  }}
                >
                  <CheckIcon />
                  {accept.isPending ? 'Bezig met accepteren…' : 'Accepteren'}
                </button>
                <button
                  type="button"
                  className="btn btn--outline-danger btn--sm"
                  disabled={isBusy}
                  onClick={() => {
                    accept.reset()
                    reject.mutate(offer.id)
                  }}
                >
                  <XIcon />
                  {reject.isPending ? 'Bezig met afwijzen…' : 'Afwijzen'}
                </button>
                {acceptBlockReason && (
                  <span id={acceptHintId} className="my-offers__action-hint">
                    {acceptBlockReason}
                  </span>
                )}
              </div>
            ) : (
              <div className="my-offers__action-row">
                <button
                  type="button"
                  className="btn btn--outline-secondary btn--sm"
                  disabled={isBusy}
                  onClick={() => cancel.mutate(offer.id)}
                >
                  <XIcon />
                  {cancel.isPending ? 'Bezig met annuleren…' : 'Annuleren'}
                </button>
              </div>
            ))}
          {actionError && (
            <Alert variant="danger" className="my-offers__error">
              {getErrorMessage(actionError)}
            </Alert>
          )}
        </div>
      )}
    </article>
  )
}

function OfferSection({ offers, direction }: { offers: OfferOverview[]; direction: Direction }) {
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
              <OfferRow offer={offer} direction={direction} />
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
          />
          <OfferSection
            offers={offers.filter((offer) => offer.offeredById === member?.id)}
            direction="sent"
          />
        </>
      )}
    </div>
  )
}
