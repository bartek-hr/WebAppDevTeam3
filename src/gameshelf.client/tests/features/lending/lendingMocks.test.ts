import { loginAs } from '../../utils'
import { api } from '@/api/client'
import type { Box, LoanRequest } from '@/types'
import { games } from '@/features/catalogue/mocks'
import { resetLendingMocks } from '@/features/lending/mocks'

beforeEach(() => {
  resetLendingMocks()
})

async function expectHttpError(request: Promise<unknown>, status: number) {
  try {
    await request
    expect.unreachable(`Verwachtte HTTP ${status}`)
  } catch (error) {
    const response = (error as { response?: { status: number; data?: { message?: string } } })
      .response
    expect(response?.status).toBe(status)
    return response?.data?.message
  }
}

// Doos 8 (van m4) heeft aanvraag 10 van m1: goedgekeurd, maar nog geen lening
const twilight = games.find((game) => game.id === 17)!

describe('POST /api/requests/:id/reject', () => {
  test('trekt een goedkeuring zonder lening in, met de game en eigenaar van de doos', async () => {
    loginAs('m4')

    const revoked = (await api.post<LoanRequest>('/requests/10/reject')).data

    expect(revoked).toMatchObject({
      id: 10,
      status: 'Rejected',
      ownerId: 'm4',
      game: { title: twilight.title },
      isBoxRemoved: false,
    })
    // Er wacht niets meer op overdracht, dus de doos kan van de lijst
    await api.delete('/boxes/8')
  })

  test('weigert een goedgekeurde aanvraag die al een lening is', async () => {
    // Aanvraag 5 op doos 3 (van m3) is lening 2 geworden
    loginAs('m3')

    const message = await expectHttpError(api.post('/requests/5/reject'), 409)

    expect(message).toBe('Deze aanvraag is al een lening en kan niet meer worden ingetrokken.')
  })
})

describe('DELETE /api/boxes/:id', () => {
  test('weigert zolang een goedgekeurde aanvraag op overdracht wacht', async () => {
    loginAs('m4')

    await expectHttpError(api.delete('/boxes/8'), 409)
  })

  test('haalt de doos van de lijst maar houdt de aanvragen leesbaar', async () => {
    loginAs('m4')
    await api.post('/requests/10/reject')
    await api.delete('/boxes/8')

    const listed = (await api.get<Box[]>('/boxes')).data
    expect(listed.some((box) => box.id === 8)).toBe(false)
    await expectHttpError(api.post('/boxes/8/requests'), 404)

    // m2 deed aanvraag 9 op doos 8 en ziet die nog, met de game en eigenaar
    loginAs('m2')
    const requests = (await api.get<LoanRequest[]>('/requests')).data
    expect(requests.find((request) => request.id === 9)).toMatchObject({
      ownerId: 'm4',
      game: { title: twilight.title },
      isBoxRemoved: true,
    })
    await expectHttpError(api.post('/boxes/8/requests'), 404)
  })
})
