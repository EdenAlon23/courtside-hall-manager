import { useTeamImage } from '../hooks/useTeams'
import { textClassOn } from '../utils/contrast'

interface TeamAvatarProps {
  team: { id: string; name: string; color: string; imageUpdatedAt?: string | null | undefined }
  /** Tailwind size classes, e.g. "size-10". */
  className?: string
}

/** The team image when there is one, otherwise the team color with its initials. Decorative: the name is always next to it. */
export function TeamAvatar({ team, className = 'size-10' }: TeamAvatarProps) {
  const url = useTeamImage(team.id, team.imageUpdatedAt)
  const initials = team.name
    .replace(/\(.*?\)/g, '')
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((word) => word[0] ?? '')
    .join('')

  return url ? (
    <img
      src={url}
      alt=""
      aria-hidden="true"
      className={`${className} shrink-0 rounded-full object-cover ring-2`}
      style={{ ['--tw-ring-color' as string]: team.color }}
    />
  ) : (
    <span
      aria-hidden="true"
      className={`${className} inline-flex shrink-0 items-center justify-center rounded-full text-sm font-black ${textClassOn(team.color)}`}
      style={{ backgroundColor: team.color }}
    >
      {initials}
    </span>
  )
}
