/** Relative luminance (WCAG 2.2) of a #rrggbb color. */
function luminance(hex: string): number {
  const [r = 0, g = 0, b = 0] = [1, 3, 5]
    .map((start) => parseInt(hex.slice(start, start + 2), 16) / 255)
    .map((channel) => (channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4))
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}

/**
 * The text class that is easier to read on a team's color: white or almost black. Coaches pick the color, so a fixed
 * white would be unreadable on orange or yellow. Above a luminance of 0.18 dark text has the higher contrast.
 */
export function textClassOn(background: string): 'text-night' | 'text-snow' {
  return luminance(background) > 0.18 ? 'text-night' : 'text-snow'
}
