import type { PlayerTwin } from '../../models/stats'
import { textClassOn } from '../../utils/contrast'
import { initialsOf } from '../../utils/twins'

/** Our player's avatar: initials on the team color, with the jersey number as a small tag. */
export function PlayerBadge({ player, className = 'size-11' }: { player: PlayerTwin; className?: string }) {
  const color = player.teams[0]?.color ?? '#f97316'
  return (
    <span
      aria-hidden="true"
      className={`${className} relative inline-flex shrink-0 items-center justify-center rounded-full font-black ${textClassOn(color)}`}
      style={{ backgroundColor: color }}
    >
      {initialsOf(player.fullName)}
      {player.jerseyNumber !== null ? (
        <span className="absolute -end-1 -bottom-1 rounded-full bg-night px-1 font-mono text-[10px] text-cyan-300 ring-1 ring-cyan-400/50">
          {player.jerseyNumber}
        </span>
      ) : null}
    </span>
  )
}
