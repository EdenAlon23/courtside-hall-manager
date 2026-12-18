import { useState } from 'react'
import { nbaPlayerImage, nbaTeamLogo } from '../../services/statsService'
import { initialsOf } from '../../utils/twins'

interface NbaHeadshotProps {
  nbaId: number
  name: string
  className?: string
}

/** ESPN headshot through our API; initials when ESPN has no photo. Decorative: the name is always shown next to it. */
export function NbaHeadshot({ nbaId, name, className = 'size-12' }: NbaHeadshotProps) {
  const [failed, setFailed] = useState(false)
  return failed ? (
    <span
      aria-hidden="true"
      className={`${className} inline-flex shrink-0 items-center justify-center rounded-full bg-cyan-400/15 font-black text-cyan-300 ring-2 ring-cyan-400/40`}
    >
      {initialsOf(name)}
    </span>
  ) : (
    <img
      src={nbaPlayerImage(nbaId)}
      alt=""
      aria-hidden="true"
      loading="lazy"
      decoding="async"
      onError={() => setFailed(true)}
      className={`${className} shrink-0 rounded-full bg-slate-100 object-cover object-top ring-2 ring-cyan-400/50`}
    />
  )
}

interface NbaLogoProps {
  abbreviation: string
  className?: string
}

export function NbaLogo({ abbreviation, className = 'size-6' }: NbaLogoProps) {
  const [failed, setFailed] = useState(false)
  return failed ? (
    <span
      aria-hidden="true"
      className={`${className} inline-flex shrink-0 items-center justify-center rounded-full bg-slate-100 font-mono text-[10px] font-bold`}
    >
      {abbreviation}
    </span>
  ) : (
    <img
      src={nbaTeamLogo(abbreviation)}
      alt=""
      aria-hidden="true"
      loading="lazy"
      decoding="async"
      onError={() => setFailed(true)}
      className={`${className} shrink-0 object-contain`}
    />
  )
}
