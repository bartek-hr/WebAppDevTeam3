import type { RecordStatus } from '../../types'

// Club rule from the case: at most three campaigns in progress at the same time
export const MAX_IN_PROGRESS = 3

// Rating in stars, only for status Played
export const MAX_RATING = 5

export const STATUS_LABELS: Record<RecordStatus, string> = {
  NotPlayed: 'Nog niet gespeeld',
  InProgress: 'Bezig',
  Played: 'Gespeeld',
}

// Colour of the status badge: becomes badge--secondary, badge--warning or badge--success
export const STATUS_VARIANTS: Record<RecordStatus, string> = {
  NotPlayed: 'secondary',
  InProgress: 'warning',
  Played: 'success',
}

export const STATUSES = Object.keys(STATUS_LABELS) as RecordStatus[]

export function isRecordStatus(value: string): value is RecordStatus {
  return (STATUSES as string[]).includes(value)
}
