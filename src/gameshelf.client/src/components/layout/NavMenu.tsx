import { useEffect, useId, useRef, useState, type ReactNode } from 'react'

interface NavMenuProps {
  // Text (or text with an icon) on the button
  label: ReactNode
  // Align the list to the right, e.g. for the user menu on the right-hand side
  alignEnd?: boolean
  // Links and buttons with className="nav-menu__item"
  children: ReactNode
}

// Dropdown menu in the navigation bar: a button that shows or hides a list of links
export default function NavMenu({ label, alignEnd = false, children }: NavMenuProps) {
  const [open, setOpen] = useState(false)
  const menuRef = useRef<HTMLDivElement>(null)
  const toggleRef = useRef<HTMLButtonElement>(null)
  const listId = useId()

  // Closes on a click elsewhere on the page or with Escape
  useEffect(() => {
    if (!open) return
    function handlePointerDown(event: PointerEvent) {
      if (!menuRef.current?.contains(event.target as Node)) setOpen(false)
    }
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setOpen(false)
        toggleRef.current?.focus()
      }
    }
    document.addEventListener('pointerdown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('pointerdown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [open])

  return (
    <div
      ref={menuRef}
      className={alignEnd ? 'nav-menu nav-menu--end' : 'nav-menu'}
      // Leaving the menu with Tab closes it
      onBlur={(event) => {
        if (event.relatedTarget && !event.currentTarget.contains(event.relatedTarget)) {
          setOpen(false)
        }
      }}
    >
      <button
        ref={toggleRef}
        type="button"
        className="nav-menu__toggle"
        aria-expanded={open}
        aria-controls={open ? listId : undefined}
        onClick={() => setOpen((isOpen) => !isOpen)}
      >
        {label}
      </button>
      {open && (
        <div
          id={listId}
          className="nav-menu__list"
          // The menu closes after choosing a link or button
          onClick={(event) => {
            if ((event.target as HTMLElement).closest('a, button')) setOpen(false)
          }}
        >
          {children}
        </div>
      )}
    </div>
  )
}
