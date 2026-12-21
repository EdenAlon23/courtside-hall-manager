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

/** Mirrors Courtside.Core.Dtos.UpdateProfileRequest. E-mail and role cannot be changed here. */
export interface UpdateProfileRequest {
  fullName: string
  phone: string | null
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
}

/** The seeded demo logins are shared by every visitor, so the server keeps them read-only (403). */
export const isSharedDemoAccount = (user: Pick<User, 'email'>) => user.email.endsWith('@courtside.demo')

export interface RegisterRequest {
  fullName: string
  email: string
  password: string
  phone?: string | undefined
  /** The privacy notice checkbox on the form; the server rejects the request without it. */
  acceptedPrivacyPolicy: boolean
}

/** Mirrors Courtside.Core.Dtos.DeleteAccountRequest. */
export interface DeleteAccountRequest {
  password: string
}
