import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { Game, WishlistItem } from '../../types'

// The backend only sends the id and title of the game
export interface WishlistItemDto {
  id: number
  ownerId: string
  ownerName: string
  gameId: number
  gameName: string
  priority: number
  note: string | null
  isFulfilled: boolean
}

// Adds the full game from the catalogue, because the page also shows the edition, category and players
async function getWishlists(): Promise<WishlistItem[]> {
  const [items, games] = await Promise.all([
    api.get<WishlistItemDto[]>('/wishlist'),
    api.get<Game[]>('/games'),
  ])
  const gamesById = new Map(games.data.map((game) => [game.id, game]))
  return items.data.flatMap(({ id, ownerId, gameId, priority, note, isFulfilled }) => {
    const game = gamesById.get(gameId)
    return game ? [{ id, ownerId, game, priority, note: note ?? undefined, isFulfilled }] : []
  })
}

export function useWishlists() {
  return useQuery({ queryKey: ['wishlist'], queryFn: getWishlists })
}
