import { Link } from 'react-router-dom'
import BoxImage from '../../components/games/BoxImage'
import Modal from '../../components/ui/Modal'
import type { Game } from '../../types'
import { formatEdition, formatPlayers, formatPlayingTime } from '../../utils/format'
import '../../components/ui/QuickViewModal.css'

// Snel de details van een game bekijken zonder de pagina te verlaten
export default function GameQuickViewModal({ game, onClose }: { game: Game; onClose: () => void }) {
  return (
    <Modal title={game.title} onClose={onClose}>
      <div className="modal__body quick-view">
        <BoxImage game={game} height={88} className="box-image--framed quick-view__image" />
        <div className="quick-view__info">
          <p className="quick-view__edition">{formatEdition(game)}</p>
          <ul className="quick-view__facts">
            <li className="badge badge--primary">{game.category}</li>
            <li className="badge badge--outline">{formatPlayers(game)}</li>
            <li className="badge badge--outline">{formatPlayingTime(game.playingTimeMinutes)}</li>
          </ul>
        </div>
      </div>
      <div className="modal__footer">
        <Link to={`/catalogue/${game.id}`} className="btn btn--primary btn--sm">
          Naar catalogus
        </Link>
      </div>
    </Modal>
  )
}
