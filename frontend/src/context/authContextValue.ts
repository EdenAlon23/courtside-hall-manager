import { createContext } from 'react'
import type { ChangePasswordRequest, DeleteAccountRequest, LoginRequest, RegisterRequest, UpdateProfileRequest, User } from '../models/auth'

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous'

export interface AuthContextValue {
  user: User | null
  status: AuthStatus
  login: (request: LoginRequest) => Promise<User>
  register: (request: RegisterRequest) => Promise<User>
  logout: () => Promise<void>
  updateProfile: (request: UpdateProfileRequest) => Promise<User>
  /** The server signs out every other session and returns fresh tokens for this one. */
  changePassword: (request: ChangePasswordRequest) => Promise<User>
  /** Deletes the account on the server (needs the password), then clears the local session. */
  deleteAccount: (request: DeleteAccountRequest) => Promise<void>
}

export const AuthContext = createContext<AuthContextValue | null>(null)
