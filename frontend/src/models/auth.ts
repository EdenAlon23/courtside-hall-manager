/** Mirrors Courtside.Core.Enums.UserRole (serialized as a string). */
export type UserRole = 'Admin' | 'Coach' | 'Player'

/** Mirrors Courtside.Core.Dtos.UserDto. */
export interface User {
  id: string
  fullName: string
  email: string
  phone: string | null
  role: UserRole
  isActive: boolean
}

/** Mirrors Courtside.Core.Dtos.AuthResponse. The refresh token is never here: it lives in an HttpOnly cookie. */
export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  user: User
}

export interface LoginRequest {
  email: string
  password: string
}

export interface RegisterRequest {
  fullName: string
  email: string
  password: string
  phone?: string | undefined
}
