import { describe, expect, it } from 'vitest'
import { textClassOn } from './contrast'

describe('textClassOn', () => {
  it.each(['#F97316', '#CA8A04', '#ffffff'])('uses dark text on the light color %s', (color) => {
    expect(textClassOn(color)).toBe('text-night')
  })

  it.each(['#2563EB', '#7C3AED', '#000000'])('uses white text on the dark color %s', (color) => {
    expect(textClassOn(color)).toBe('text-snow')
  })
})
