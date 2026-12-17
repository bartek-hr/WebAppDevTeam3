import { useMembers } from './api'
import { useAuth } from './useAuth'

// Only in mock mode: switch members to test "mine" and "someone else's" (and the committee)
export default function MockMemberSwitcher() {
  const { member, login } = useAuth()
  const { data: members = [] } = useMembers()

  return (
    <>
      <hr className="nav-menu__divider" />
      <div className="nav-menu__header">Wissel van lid (mock)</div>
      {members.map((m) => (
        <button
          key={m.id}
          type="button"
          className="nav-menu__item"
          aria-current={m.id === member?.id ? 'true' : undefined}
          onClick={() => login({ userNameOrEmail: m.userName, password: 'mock' })}
        >
          {m.userName}
          {m.isCommittee && ' (bestuur)'}
        </button>
      ))}
    </>
  )
}
