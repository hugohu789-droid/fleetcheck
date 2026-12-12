import type { ApiSchema } from '@/shared/api/types'

/** The user types come from the API contract (docs/frontend.md); the code unions narrow its strings. */
export type User = ApiSchema<'UserResponse'>
export type UserList = ApiSchema<'PagedResponseOfUserResponse'>
export type UserWithPassword = ApiSchema<'UserWithPasswordResponse'>
export type CreateUserRequest = ApiSchema<'CreateUserRequest'>
export type UpdateUserRequest = ApiSchema<'UpdateUserRequest'>

export const userStatuses = ['active', 'disabled'] as const
export type UserStatus = (typeof userStatuses)[number]

/** The roles an Org Admin gives with the fixed roles (specs/users.md); editable roles come with task 4. */
export const organisationRoles = ['org_admin', 'org_user'] as const

export interface UserListQuery {
  page: number
  pageSize: number
  search?: string
  status?: UserStatus
  role?: string
  sort?: string
}

/** The API's limits (specs/users.md, User), checked here first so the form says so before sending. */
export const limits = { email: 254, displayName: 200, phone: 30, jobTitle: 100 } as const

/** The account writes that ask for a confirmation first. */
export type UserAction = 'disable' | 'enable' | 'reset-password'
