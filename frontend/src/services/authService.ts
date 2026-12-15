import type { AuthResponse, LoginRequest, RegisterRequest, User } from '../models/auth'
import { apiRequest } from './apiClient'

export const authService = {
  login: (request: LoginRequest) => apiRequest<AuthResponse>('POST', '/auth/login', { body: request }),
  register: (request: RegisterRequest) => apiRequest<AuthResponse>('POST', '/auth/register', { body: request }),
  refresh: () => apiRequest<AuthResponse>('POST', '/auth/refresh', { skipAuthRetry: true }),
  logout: () => apiRequest<void>('POST', '/auth/logout', { skipAuthRetry: true }),
  me: () => apiRequest<User>('GET', '/auth/me'),
}
