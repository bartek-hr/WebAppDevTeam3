import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../api/client'
import { getErrorMessage } from '../../api/errors'
import Alert from '../../components/ui/Alert'
import PageSpinner from '../../components/ui/PageSpinner'

interface WishlistItem {
  id: number
  ownerId: string
  ownerName: string
  gameId: number
  gameName: string
  priority: number
  note?: string | null
  isFulfilled: boolean
}

interface WishlistFormDto {
  gameId: number
  priority: number
  note: string | null
}

export default function MyWishlistPage() {
  const queryClient = useQueryClient()

  const [gameId, setGameId] = useState('')
  const [priority, setPriority] = useState(3)
  const [note, setNote] = useState('')
  const [editingId, setEditingId] = useState<number | null>(null)
  const [formError, setFormError] = useState('')

  const wishlistQuery = useQuery({
    queryKey: ['my-wishlist'],
    queryFn: async () =>
      (await api.get<WishlistItem[]>('/wishlist/mine')).data,
  })

  const refreshWishlist = () =>
    queryClient.invalidateQueries({ queryKey: ['my-wishlist'] })

  const createMutation = useMutation({
    mutationFn: async (dto: WishlistFormDto) =>
      (await api.post('/wishlist', dto)).data,
    onSuccess: () => {
      void refreshWishlist()
      resetForm()
    },
    onError: (error) => {
      setFormError(getErrorMessage(error))
    },
  })

  const updateMutation = useMutation({
    mutationFn: async ({
      id,
      dto,
    }: {
      id: number
      dto: WishlistFormDto
    }) => (await api.put(`/wishlist/${id}`, dto)).data,
    onSuccess: () => {
      void refreshWishlist()
      resetForm()
    },
    onError: (error) => {
      setFormError(getErrorMessage(error))
    },
  })

  const deleteMutation = useMutation({
    mutationFn: async (id: number) =>
      api.delete(`/wishlist/${id}`),
    onSuccess: () => {
      void refreshWishlist()
    },
    onError: (error) => {
      setFormError(getErrorMessage(error))
    },
  })

  const wishlist = wishlistQuery.data ?? []

  function resetForm() {
    setGameId('')
    setPriority(3)
    setNote('')
    setEditingId(null)
    setFormError('')
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFormError('')

    const parsedGameId = Number(gameId)

    if (!Number.isInteger(parsedGameId) || parsedGameId <= 0) {
      setFormError('Vul een geldig game-ID in.')
      return
    }

    if (priority < 1 || priority > 5) {
      setFormError('Prioriteit moet tussen 1 en 5 liggen.')
      return
    }

    const dto: WishlistFormDto = {
      gameId: parsedGameId,
      priority,
      note: note.trim() || null,
    }

    if (editingId !== null) {
      updateMutation.mutate({
        id: editingId,
        dto,
      })
    } else {
      createMutation.mutate(dto)
    }
  }

  function handleEdit(item: WishlistItem) {
    setEditingId(item.id)
    setGameId(String(item.gameId))
    setPriority(item.priority)
    setNote(item.note ?? '')
    setFormError('')

    window.scrollTo({
      top: 0,
      behavior: 'smooth',
    })
  }

  function handleDelete(id: number) {
    if (!window.confirm('Weet je zeker dat je dit wishlistitem wilt verwijderen?')) {
      return
    }

    setFormError('')
    deleteMutation.mutate(id)
  }

  const isSaving = createMutation.isPending || updateMutation.isPending

  return (
    <div className="my-wishlist-page">
      <div className="page-header">
        <h1>Mijn verlanglijst</h1>
      </div>

      <p className="text-muted">
        Beheer de games die je graag wilt hebben.
      </p>

      {formError && (
        <Alert variant="danger">
          {formError}
        </Alert>
      )}

      <section className="card my-wishlist-page__form">
        <h2>
          {editingId !== null ? 'Wishlistitem aanpassen' : 'Game toevoegen'}
        </h2>

        <form onSubmit={handleSubmit}>
          <div className="field">
            <label className="field__label" htmlFor="wishlist-game">
              Game ID
            </label>

            <input
              id="wishlist-game"
              className="input"
              type="number"
              min="1"
              required
              value={gameId}
              onChange={(event) => setGameId(event.target.value)}
              placeholder="Bijvoorbeeld 12"
              disabled={isSaving}
            />
          </div>

          <div className="field">
            <label className="field__label" htmlFor="wishlist-priority">
              Prioriteit
            </label>

            <select
              id="wishlist-priority"
              className="input"
              value={priority}
              onChange={(event) => setPriority(Number(event.target.value))}
              disabled={isSaving}
            >
              <option value={1}>1 - Laag</option>
              <option value={2}>2 - Normaal</option>
              <option value={3}>3 - Gemiddeld</option>
              <option value={4}>4 - Hoog</option>
              <option value={5}>5 - Zeer hoog</option>
            </select>
          </div>

          <div className="field">
            <label className="field__label" htmlFor="wishlist-note">
              Notitie
            </label>

            <textarea
              id="wishlist-note"
              className="input"
              value={note}
              onChange={(event) => setNote(event.target.value)}
              placeholder="Waarom wil je deze game hebben?"
              rows={3}
              disabled={isSaving}
            />
          </div>

          <div className="cluster">
            <button
              type="submit"
              className="btn btn--primary"
              disabled={isSaving}
            >
              {isSaving
                ? 'Bezig...'
                : editingId !== null
                  ? 'Wijzigingen opslaan'
                  : 'Toevoegen'}
            </button>

            {editingId !== null && (
              <button
                type="button"
                className="btn btn--outline-primary"
                onClick={resetForm}
                disabled={isSaving}
              >
                Annuleren
              </button>
            )}
          </div>
        </form>
      </section>

      <section className="my-wishlist-page__items">
        <h2>Mijn games ({wishlist.length})</h2>

        {wishlistQuery.isLoading && <PageSpinner />}

        {wishlistQuery.isError && (
          <Alert variant="danger">
            De verlanglijst kon niet geladen worden.{' '}
            {getErrorMessage(wishlistQuery.error)}{' '}
            <button
              type="button"
              className="btn btn--link"
              onClick={() => void wishlistQuery.refetch()}
            >
              Opnieuw proberen
            </button>
          </Alert>
        )}

        {!wishlistQuery.isLoading &&
          !wishlistQuery.isError &&
          wishlist.length === 0 && (
            <Alert variant="neutral">
              Je hebt nog geen games op je verlanglijst staan.
            </Alert>
          )}

        {!wishlistQuery.isLoading &&
          !wishlistQuery.isError &&
          wishlist.length > 0 && (
            <div className="my-wishlist-page__grid">
              {wishlist.map((item) => (
                <article className="card my-wishlist-card" key={item.id}>
                  <div className="my-wishlist-card__content">
                    <div>
                      <h3>{item.gameName}</h3>
                      <p className="text-muted">
                        Game ID: {item.gameId}
                      </p>
                    </div>

                    <div className="cluster">
                      <span className="badge badge--outline">
                        Prioriteit {item.priority}
                      </span>

                      {item.isFulfilled && (
                        <span className="badge badge--success">
                          Vervuld
                        </span>
                      )}
                    </div>

                    {item.note && (
                      <p className="my-wishlist-card__note">
                        {item.note}
                      </p>
                    )}
                  </div>

                  <div className="my-wishlist-card__actions">
                    {!item.isFulfilled && (
                      <button
                        type="button"
                        className="btn btn--outline-primary"
                        onClick={() => handleEdit(item)}
                      >
                        Bewerken
                      </button>
                    )}

                    <button
                      type="button"
                      className="btn btn--outline-primary"
                      onClick={() => handleDelete(item.id)}
                      disabled={deleteMutation.isPending}
                    >
                      Verwijderen
                    </button>
                  </div>
                </article>
              ))}
            </div>
          )}
      </section>
    </div>
  )
}