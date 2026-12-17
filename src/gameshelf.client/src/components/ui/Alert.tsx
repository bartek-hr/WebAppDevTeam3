import type { ReactNode } from 'react'
import { XIcon } from './Icons'

export type AlertVariant = 'danger' | 'warning' | 'info' | 'success' | 'neutral'

interface AlertProps {
  variant: AlertVariant
  children: ReactNode
  // Shows a cross to close the alert
  onClose?: () => void
  className?: string
}

// Message in a coloured box. A screen reader reads errors and warnings out at once
// (role="alert") and the rest (e.g. "still empty") politely (role="status").
export default function Alert({ variant, children, onClose, className }: AlertProps) {
  const urgent = variant === 'danger' || variant === 'warning'
  const classes = ['alert', `alert--${variant}`, onClose && 'alert--dismissible', className]
  return (
    <div role={urgent ? 'alert' : 'status'} className={classes.filter(Boolean).join(' ')}>
      {children}
      {onClose && (
        <button
          type="button"
          className="close-btn alert__close"
          aria-label="Sluiten"
          onClick={onClose}
        >
          <XIcon />
        </button>
      )}
    </div>
  )
}
