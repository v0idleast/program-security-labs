import { Link } from 'react-router'
import { buttonClass } from '../../lib/ui'
import { EmptyState } from '../StatePanels'

/** Shown for every 404 in groups: the server does not say whether something never existed or is no longer accessible. */
export function GroupUnavailable({ title, text, backTo, backLabel }: { title: string; text: string; backTo: string; backLabel: string }) {
  return (
    <EmptyState
      title={title}
      text={text}
      action={
        <Link to={backTo} className={buttonClass('primary')}>
          {backLabel}
        </Link>
      }
    />
  )
}
