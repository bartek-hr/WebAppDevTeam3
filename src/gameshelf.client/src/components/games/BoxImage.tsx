import type { Game } from '../../types'
import { BoxIcon } from '../ui/Icons'
import './BoxImage.css'

interface BoxImageProps {
  game: Pick<Game, 'title' | 'boxImageUrl'>
  height?: number
  // Extra classes, e.g. "card__img" in a card or "box-image--framed" (border and rounded corners)
  className?: string
}

// Photo of the box, or a placeholder when nobody has a photo
export default function BoxImage({ game, height = 160, className }: BoxImageProps) {
  if (game.boxImageUrl) {
    return (
      <img
        src={game.boxImageUrl}
        alt={`Doos van ${game.title}`}
        className={['box-image', className].filter(Boolean).join(' ')}
        style={{ height }}
      />
    )
  }
  return (
    <div
      className={['box-image', 'box-image--placeholder', className].filter(Boolean).join(' ')}
      style={{ height }}
      aria-hidden="true"
    >
      <BoxIcon size={Math.round(height / 3)} />
    </div>
  )
}
