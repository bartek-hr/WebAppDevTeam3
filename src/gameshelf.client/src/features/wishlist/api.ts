import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { WishlistItem } from '../../types'

export function useWishlists() {
  return useQuery({
    queryKey: ['wishlist'],
    queryFn: async () => (await api.get<WishlistItem[]>('/wishlist')).data,
  })
}
