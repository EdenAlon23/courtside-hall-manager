import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { UserRole } from '../models/auth'
import { userAdminService } from '../services/userAdminService'

const USERS_ROOT = ['admin-users'] as const

export function useAdminUsers(search: string, page: number, enabled: boolean) {
  return useQuery({
    queryKey: [...USERS_ROOT, 'list', { search, page }],
    queryFn: () => userAdminService.list(search, page),
    placeholderData: keepPreviousData,
    enabled,
  })
}

/** Cards a user can be connected to (story A4). Only fetched while the connect dialog is open. */
export function useAdminPlayerCandidates(userId: string | null, search: string) {
  return useQuery({
    queryKey: [...USERS_ROOT, 'candidates', userId, search],
    queryFn: () => userAdminService.playerCandidates(userId as string, search),
    enabled: userId !== null,
  })
}

function useInvalidatingMutation<TVariables, TResult>(mutationFn: (variables: TVariables) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: USERS_ROOT }),
  })
}

export const useSetUserRole = () =>
  useInvalidatingMutation(({ id, role }: { id: string; role: UserRole }) => userAdminService.setRole(id, role))

export const useSetUserActive = () =>
  useInvalidatingMutation(({ id, isActive }: { id: string; isActive: boolean }) => userAdminService.setActive(id, isActive))

export const useConnectPlayer = () =>
  useInvalidatingMutation(({ id, playerId }: { id: string; playerId: string }) => userAdminService.connectPlayer(id, playerId))

export const useDisconnectPlayer = () => useInvalidatingMutation((id: string) => userAdminService.disconnectPlayer(id))
