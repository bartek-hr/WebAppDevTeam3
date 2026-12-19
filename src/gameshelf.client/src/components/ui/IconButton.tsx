import type { ButtonHTMLAttributes, ReactNode } from 'react'

interface IconButtonProps extends Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'children'> {
  icon: ReactNode
  // Short text in the tooltip
  tooltip: string
  // For screen readers and tests, e.g. "Bewerk Catan". Defaults to the tooltip.
  label?: string
  // Colour of the border and the icon (see .btn--outline-* in styles/components.css)
  variant?: 'outline-primary' | 'outline-secondary' | 'outline-success' | 'outline-danger'
}

// Small button with only an icon; the explanation is in the tooltip (data-tooltip, pure CSS)
export default function IconButton({
  icon,
  tooltip,
  label,
  variant = 'outline-secondary',
  className,
  type = 'button',
  ...props
}: IconButtonProps) {
  const classes = ['btn', 'btn--sm', 'btn--icon', `btn--${variant}`, className]
  return (
    <button
      type={type}
      className={classes.filter(Boolean).join(' ')}
      aria-label={label ?? tooltip}
      data-tooltip={tooltip}
      {...props}
    >
      {icon}
    </button>
  )
}
