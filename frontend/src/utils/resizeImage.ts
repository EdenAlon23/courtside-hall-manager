/** Longest side of a stored team image. Enough for a sharp 128px avatar on a 3x screen, and well under the 1 MB limit. */
export const TEAM_IMAGE_MAX_SIDE = 512

export const ACCEPTED_IMAGE_TYPES = ['image/png', 'image/jpeg', 'image/webp'] as const

/**
 * Re-encodes a picked photo in the browser before upload: scales it down and draws it onto a canvas.
 * Drawing drops EXIF metadata (GPS location, camera serial), so a phone photo of the team does not leak where it was taken.
 * The server still checks type and size; this is for privacy and a fast upload, not for security.
 */
export async function resizeImage(file: Blob, maxSide = TEAM_IMAGE_MAX_SIDE): Promise<Blob> {
  const bitmap = await createImageBitmap(file)
  const scale = Math.min(1, maxSide / Math.max(bitmap.width, bitmap.height))
  const width = Math.max(1, Math.round(bitmap.width * scale))
  const height = Math.max(1, Math.round(bitmap.height * scale))

  const canvas = document.createElement('canvas')
  canvas.width = width
  canvas.height = height
  const context = canvas.getContext('2d')
  if (!context) throw new Error('Canvas is not available')
  context.drawImage(bitmap, 0, 0, width, height)
  bitmap.close()

  const encode = (type: string) => new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, type, 0.85))
  // WebP keeps transparency for logos and is smaller; older Safari cannot encode it and silently returns PNG.
  const webp = await encode('image/webp')
  const blob = webp?.type === 'image/webp' ? webp : await encode('image/jpeg')
  if (!blob) throw new Error('Could not encode the image')
  return blob
}
