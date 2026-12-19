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

// Box 8 (of m4) has request 10 from m1: approved, but no loan yet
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
    // Nothing is waiting for handover anymore, so the box can leave the list
    await api.delete('/boxes/8')
  })

  test('weigert een goedgekeurde aanvraag die al een lening is', async () => {
    // Request 5 on box 3 (of m3) became loan 2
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

    // m2 made request 9 on box 8 and still sees it, with the game and owner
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
