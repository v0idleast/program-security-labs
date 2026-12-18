import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { disableTwoFactor, fetchTwoFactor, renewRecoveryCodes } from '../../api/auth'
import { useAuth } from '../../hooks/useAuth'
import { buttonClass, cardSurface } from '../../lib/ui'
import { Spinner } from '../Spinner'
import { ConfirmIdentityDialog } from './ConfirmIdentityDialog'
import { RecoveryCodesDialog } from './RecoveryCodesDialog'
import { TwoFactorSetupDialog } from './TwoFactorSetupDialog'

const dateFormat = new Intl.DateTimeFormat('en', { dateStyle: 'long' })
const fewCodes = 3

export function TwoFactorSection() {
  const { continueWith } = useAuth()
  const queryClient = useQueryClient()
  const { data: status, isError } = useQuery({ queryKey: ['two-factor'], queryFn: ({ signal }) => fetchTwoFactor(signal) })
  const [dialog, setDialog] = useState<'setup' | 'disable' | 'renew' | null>(null)
  const [codes, setCodes] = useState<string[] | null>(null)

  const refresh = () => queryClient.invalidateQueries({ queryKey: ['two-factor'] })

  return (
    <section aria-labelledby="two-factor-title" className={`${cardSurface} space-y-4 p-5`}>
      <div>
        <h2 id="two-factor-title" className="font-semibold">
          Two-factor sign-in
        </h2>
        <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">
          After the password StudyForge asks for a code from an app on your phone. Somebody who learns your password still cannot sign in.
        </p>
      </div>

      {isError && <p className="text-sm text-red-600 dark:text-red-400">Could not load the state of two-factor sign-in.</p>}
      {!status && !isError && <Spinner />}
      {status && !status.isEnabled && (
        <>
          {status.isRequired && <p className="text-sm font-medium text-amber-800 dark:text-amber-300">Administrators need it to open the administration.</p>}
          <button type="button" className={buttonClass('primary')} onClick={() => setDialog('setup')}>
            Turn on
          </button>
        </>
      )}
      {status?.isEnabled && (
        <>
          <p className="text-sm">
            <span className="font-medium text-emerald-700 dark:text-emerald-400">On</span> since {dateFormat.format(new Date(status.enabledAt!))}. Recovery codes left: {status.recoveryCodesLeft}.
          </p>
          {status.recoveryCodesLeft <= fewCodes && <p className="text-sm font-medium text-amber-800 dark:text-amber-300">Make new recovery codes before you run out of them.</p>}
          <div className="flex flex-wrap gap-2">
            <button type="button" className={buttonClass('secondary')} onClick={() => setDialog('renew')}>
              New recovery codes
            </button>
            {!status.isRequired && (
              <button type="button" className={buttonClass('dangerGhost')} onClick={() => setDialog('disable')}>
                Turn off
              </button>
            )}
          </div>
        </>
      )}

      {dialog === 'setup' && (
        <TwoFactorSetupDialog
          onClose={() => setDialog(null)}
          onEnabled={(session, recoveryCodes) => {
            continueWith(session)
            setDialog(null)
            setCodes(recoveryCodes)
            void refresh()
          }}
        />
      )}
      {dialog === 'disable' && (
        <ConfirmIdentityDialog
          title="Turn off two-factor sign-in?"
          description="From then on the password alone is enough. All other devices are signed out."
          confirmLabel="Turn off"
          danger
          onClose={() => setDialog(null)}
          onConfirm={async (password, code) => {
            continueWith(await disableTwoFactor(password, code))
            await refresh()
          }}
        />
      )}
      {dialog === 'renew' && (
        <ConfirmIdentityDialog
          title="Make new recovery codes?"
          description="The codes you have now stop working."
          confirmLabel="Make new codes"
          onClose={() => setDialog(null)}
          onConfirm={async (password, code) => {
            setCodes((await renewRecoveryCodes(password, code)).recoveryCodes)
            await refresh()
          }}
        />
      )}
      {codes && <RecoveryCodesDialog codes={codes} onClose={() => setCodes(null)} />}
    </section>
  )
}
