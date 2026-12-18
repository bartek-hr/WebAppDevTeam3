import { addDays, differenceInCalendarDays, format, parseISO } from 'date-fns'
import { nl } from 'date-fns/locale'
import { z } from 'zod'
import type { Loan, LoanRequest } from '../../types'

// Maximum loan period in days, a constant until the backend provides it
export const MAX_LOAN_DAYS = 28

// Default loan period that the form suggests
export const SUGGESTED_LOAN_DAYS = 14

// Dates go over the API as 'yyyy-MM-dd'
export function toDateString(date: Date) {
  return format(date, 'yyyy-MM-dd')
}

// A date from the API as Dutch text, e.g. '7 maart 2019'
export function formatDate(date: string) {
  return format(parseISO(date), 'd MMMM yyyy', { locale: nl })
}

// When extending, the period also counts from the start date
export function maxReturnDate(startDate: string) {
  return toDateString(addDays(parseISO(startDate), MAX_LOAN_DAYS))
}

// Late once the return date has passed and the box is not back yet
export function isLoanLate(loan: Pick<Loan, 'returnDate' | 'returnedOn'>, today = new Date()) {
  return !loan.returnedOn && differenceInCalendarDays(today, parseISO(loan.returnDate)) > 0
}

// Number of days until the return date; negative if it has already passed
export function daysUntilReturn(returnDate: string, today = new Date()) {
  return differenceInCalendarDays(parseISO(returnDate), today)
}

// The first day a loan is late: the day after the return date
export function lateSince(returnDate: string) {
  return toDateString(addDays(parseISO(returnDate), 1))
}

// The DTO has no requestId: started = the requester borrowed the box on or after the request date
export function isLoanStarted(
  request: Pick<LoanRequest, 'boxId' | 'requesterId' | 'createdOn'>,
  loans: Loan[],
) {
  return loans.some(
    (loan) =>
      loan.boxId === request.boxId &&
      loan.borrowerId === request.requesterId &&
      loan.startDate >= request.createdOn,
  )
}

type ExtendableLoan = Pick<Loan, 'startDate' | 'returnDate' | 'returnedOn' | 'isExtended'>

// Why this loan cannot be extended, or null if it can
export function getExtendBlockReason(loan: ExtendableLoan, today = new Date()) {
  if (loan.returnedOn) return 'Deze doos is al teruggebracht'
  if (loan.isExtended) return 'Je hebt deze lening al een keer verlengd'
  if (isLoanLate(loan, today)) return 'Te laat: verlengen kan niet meer'
  if (loan.returnDate >= maxReturnDate(loan.startDate)) {
    return 'De maximale uitleentermijn is al bereikt'
  }
  return null
}

// Offering or editing a box, shared by the form and the mock API
export const boxSchema = z.object({
  gameId: z.number({ error: 'Kies een game' }).int('Kies een game'),
  condition: z
    .string()
    .trim()
    .min(1, 'Beschrijf de staat van de doos')
    .max(500, 'Maximaal 500 tekens'),
})

export type NewBox = z.infer<typeof boxSchema>

// Editing only changes the condition, the game stays the same
export const boxConditionSchema = boxSchema.pick({ condition: true })

export type BoxConditionUpdate = z.infer<typeof boxConditionSchema>

// Limits for a new return date, both inclusive (also for min/max of the date field)
export interface ReturnDateBounds {
  earliest: string
  latest: string
}

// Starting a loan: from tomorrow, at most the maximum period from today
export function startLoanBounds(today = new Date()): ReturnDateBounds {
  return {
    earliest: toDateString(addDays(today, 1)),
    latest: toDateString(addDays(today, MAX_LOAN_DAYS)),
  }
}

// Suggestion when starting: two weeks, but never past the maximum period
export function suggestedReturnDate(today = new Date()) {
  const suggested = toDateString(addDays(today, SUGGESTED_LOAN_DAYS))
  const { latest } = startLoanBounds(today)
  return suggested < latest ? suggested : latest
}

// Extending: later than the current return date, but within the period from the start
export function extendLoanBounds(loan: Pick<Loan, 'startDate' | 'returnDate'>): ReturnDateBounds {
  return {
    earliest: toDateString(addDays(parseISO(loan.returnDate), 1)),
    latest: maxReturnDate(loan.startDate),
  }
}

export function returnDateSchema({ earliest, latest }: ReturnDateBounds) {
  return z.object({
    returnDate: z.iso
      .date({ error: 'Kies een inleverdatum' })
      .refine((date) => date >= earliest, `Kies een datum vanaf ${formatDate(earliest)}`)
      .refine((date) => date <= latest, `Kies uiterlijk ${formatDate(latest)}`),
  })
}

export type ReturnDateInput = z.infer<ReturnType<typeof returnDateSchema>>

export const startLoanSchema = (today = new Date()) => returnDateSchema(startLoanBounds(today))

export const extendLoanSchema = (loan: Pick<Loan, 'startDate' | 'returnDate'>) =>
  returnDateSchema(extendLoanBounds(loan))
