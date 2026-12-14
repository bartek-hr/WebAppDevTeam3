import { api } from '@/api/client'
import type { Signup } from '@/types'
import { loginAs } from '../../utils'
import { resetSessionMocks, type Session } from '@/features/sessions/mocks'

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

const signupsOf = async (sessionId: number) =>
  (await api.get<Signup[]>(`/sessions/${sessionId}/signups`)).data

test('aanmelden geeft een bevestigde plek zolang er plekken vrij zijn', async () => {
  loginAs('m2')

  const { data } = await api.post<Signup>('/sessions/1/signups')

  expect(data).toMatchObject({ sessionId: 1, memberId: 'm2', isConfirmed: true })
})

test('aanmelden voor een volle avond komt achteraan op de wachtlijst', async () => {
  loginAs('m2')
  await api.delete('/sessions/3/signups/me')

  const { data } = await api.post<Signup>('/sessions/3/signups')

  expect(data.isConfirmed).toBe(false)
  const waiting = (await signupsOf(3)).filter((signup) => !signup.isConfirmed)
  expect(waiting.map((signup) => signup.memberId)).toEqual(['m6', 'm2'])
})

test('bij afmelden gaat de vrije plek naar de eerste wachtende', async () => {
  loginAs('m3')

  await api.delete('/sessions/3/signups/me')

  const signups = await signupsOf(3)
  expect(signups.filter((s) => s.isConfirmed).map((s) => s.memberId)).toEqual([
    'm4',
    'm5',
    'm1',
    'm6',
  ])
  expect(signups.filter((s) => !s.isConfirmed).map((s) => s.memberId)).toEqual(['m2'])
})

test('afmelden van de wachtlijst schuift niemand door', async () => {
  loginAs('m6')

  await api.delete('/sessions/3/signups/me')

  const waiting = (await signupsOf(3)).filter((signup) => !signup.isConfirmed)
  expect(waiting.map((signup) => signup.memberId)).toEqual(['m2'])
})

test('aanmelden en afmelden vragen om in te loggen', async () => {
  await expect(api.post('/sessions/1/signups')).rejects.toMatchObject({ response: { status: 401 } })
  await expect(api.delete('/sessions/3/signups/me')).rejects.toMatchObject({
    response: { status: 401 },
  })
})

test('je kunt je niet twee keer voor dezelfde avond aanmelden', async () => {
  loginAs('m2')
  await api.post('/sessions/1/signups')

  await expect(api.post('/sessions/1/signups')).rejects.toMatchObject({
    response: { status: 409, data: { message: 'Je bent al aangemeld voor deze spelavond.' } },
  })
  expect(await signupsOf(1)).toHaveLength(1)
})

test('aanmelden voor een geannuleerde avond kan niet', async () => {
  loginAs('m1')

  await expect(api.post('/sessions/4/signups')).rejects.toMatchObject({
    response: { status: 409 },
  })
  expect(await signupsOf(4)).toHaveLength(3)
})
