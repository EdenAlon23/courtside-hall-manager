import type { AuthResponse, ChangePasswordRequest, LoginRequest, RegisterRequest, UpdateProfileRequest, User } from '../models/auth'
import { apiRequest } from './apiClient'

export const authService = {
  login: (request: LoginRequest) => apiRequest<AuthResponse>('POST', '/auth/login', { body: request }),
  register: (request: RegisterRequest) => apiRequest<AuthResponse>('POST', '/auth/register', { body: request }),
  refresh: () => apiRequest<AuthResponse>('POST', '/auth/refresh', { skipAuthRetry: true }),
  logout: () => apiRequest<void>('POST', '/auth/logout', { skipAuthRetry: true }),
  me: () => apiRequest<User>('GET', '/auth/me'),
  updateMe: (request: UpdateProfileRequest) => apiRequest<User>('PUT', '/auth/me', { body: request }),
  changePassword: (request: ChangePasswordRequest) => apiRequest<AuthResponse>('POST', '/auth/change-password', { body: request }),
}
