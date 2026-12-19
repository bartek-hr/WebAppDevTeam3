import { useState } from 'react'
import { ReturnIcon } from '../../../components/ui/Icons'
import type { Box, Loan } from '../../../types'
import ReturnLoanModal from '../modals/ReturnLoanModal'

interface ReturnLoanButtonProps {
  loan: Loan
  box?: Box
  borrowerName?: string
  // The committee receives the box on behalf of the owner
  label?: string
}

export default function ReturnLoanButton({
  loan,
  box,
  borrowerName,
  label = 'Teruggebracht',
}: ReturnLoanButtonProps) {
  const [isReturning, setIsReturning] = useState(false)

  return (
    <>
      <button
        type="button"
        className="btn btn--outline-success btn--sm lending-space-top"

        onClick={() => setIsReturning(true)}
      >
        <ReturnIcon />
        {label}
      </button>

      {isReturning && (
        <ReturnLoanModal
          loan={loan}
          box={box}
          borrowerName={borrowerName}
          confirmLabel={label}
          onClose={() => setIsReturning(false)}
        />
      )}
    </>
  )
}
