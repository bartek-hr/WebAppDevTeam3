import { api } from '../../api/client'
import type { Signup } from '../../types'
import { resetSessionMocks, type Session } from './mocks'

beforeEach(() => resetSessionMocks())

test('bezetting telt alleen de bevestigde aanmeldingen', async () => {
  const { data } = await api.get<Session[]>('/sessions')

  const poker = data.find((session) => session.title === 'Pokeravond')!
  expect(poker).toMatchObject({ capacity: 4, registered: 4 })
})

test('aanmeldingen komen op volgorde van aanmelden, wachtlijst achteraan', async () => {
  const { data } = await api.get<Signup[]>('/sessions/3/signups')

  expect(data.map((signup) => signup.memberId)).toEqual(['m3', 'm4', 'm5', 'm1', 'm6', 'm2'])
  expect(data.filter((signup) => !signup.isConfirmed).map((s) => s.memberId)).toEqual(['m6', 'm2'])
})

test('aanmeldingen van een onbekende avond geven 404', async () => {
  await expect(api.get('/sessions/999/signups')).rejects.toMatchObject({
    response: { status: 404 },
  })
})
