import { Link } from 'react-router-dom'
import { getErrorMessage } from '../../api/errors'
import Alert from '../../components/ui/Alert'
import Modal from '../../components/ui/Modal'
import type { Member } from '../../types'
import { useMemberShelves } from '../shelves/api'
import '../../components/ui/QuickViewModal.css'

// Snel de planken van een lid bekijken zonder de pagina te verlaten
export default function MemberQuickViewModal({
  member,
  onClose,
}: {
  member: Pick<Member, 'id' | 'userName'>
  onClose: () => void
}) {
  const { data: shelves, isPending, error } = useMemberShelves(member.id)
  const publicShelves = shelves?.filter((shelf) => shelf.isPublic) ?? []

  return (
    <Modal title={member.userName} onClose={onClose}>
      <div className="modal__body">
        {isPending ? (
          <p className="text-muted text-small">Planken laden…</p>
        ) : error ? (
          <Alert variant="danger">{getErrorMessage(error)}</Alert>
        ) : publicShelves.length === 0 ? (
          <p className="text-muted text-small">Nog geen openbare planken.</p>
        ) : (
          <ul className="quick-view__shelves" aria-label="Openbare planken">
            {publicShelves.map((shelf) => (
              <li key={shelf.id}>
                <Link to={`/shelves/${shelf.id}`}>{shelf.name}</Link>
                <span className="text-muted text-small">
                  {shelf.recordIds.length} {shelf.recordIds.length === 1 ? 'game' : 'games'}
                </span>
              </li>
            ))}
          </ul>
        )}
      </div>
      <div className="modal__footer">
        <Link to={`/members/${member.id}`} className="btn btn--primary btn--sm">
          Naar profiel
        </Link>
      </div>
    </Modal>
  )
}
