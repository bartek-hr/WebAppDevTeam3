import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { XIcon } from './Icons'

interface ModalProps {
  title: ReactNode
  onClose: () => void
  // Put the content in <div className="modal__body"> and the buttons in <div className="modal__footer">
  children: ReactNode
}

/**
 * Dialog based on the HTML <dialog> element. The browser takes care of the dark backdrop,
 * keeps the focus inside the dialog and blocks the rest of the page.
 * It closes with the cross, with Escape and by clicking next to the dialog.
 *
 * Do you want the focus in a certain field on opening? Give that field data-autofocus
 * (React's autoFocus does not work, because the dialog is still closed at that point).
 */
export default function Modal({ title, onClose, children }: ModalProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  // Only close if the click also started outside the dialog (not when selecting text and letting go)
  const pressedOutside = useRef(false)
  const titleId = useId()
  // The element that had the focus before opening (usually the button that opened the dialog)
  const [opener] = useState(() => document.activeElement)

  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog) return
    if (!dialog.open) {
      // jsdom (the tests) does not know showModal(); there the dialog is simply open
      if (typeof dialog.showModal === 'function') dialog.showModal()
      else dialog.setAttribute('open', '')
      dialog.querySelector<HTMLElement>('[data-autofocus]')?.focus()
    }
    // Give the focus back after closing, so keyboard users can continue where they were
    return () => {
      if (opener instanceof HTMLElement) opener.focus()
    }
  }, [opener])

  return (
    <dialog
      ref={dialogRef}
      className="modal"
      aria-labelledby={titleId}
      onCancel={(event) => {
        // Escape: React decides whether the dialog closes (it disappears through onClose)
        event.preventDefault()
        onClose()
      }}
      // If the browser closes the dialog itself after all (e.g. Escape twice), update the state as well
      onClose={onClose}
      onPointerDown={(event) => {
        pressedOutside.current = event.target === event.currentTarget
      }}
      onClick={(event) => {
        if (pressedOutside.current && event.target === event.currentTarget) onClose()
      }}
    >
      <div className="modal__content">
        <div className="modal__header">
          <h2 id={titleId} className="modal__title">
            {title}
          </h2>
          <button type="button" className="close-btn" aria-label="Sluiten" onClick={onClose}>
            <XIcon />
          </button>
        </div>
        {children}
      </div>
    </dialog>
  )
}
