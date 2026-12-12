import type { ApiSchema } from '@/shared/api/types'

/** The user types come from the API contract (docs/frontend.md); the code unions narrow its strings. */
export type User = ApiSchema<'UserResponse'>
export type UserList = ApiSchema<'PagedResponseOfUserResponse'>
export type UserWithPassword = ApiSchema<'UserWithPasswordResponse'>
export type CreateUserRequest = ApiSchema<'CreateUserRequest'>
export type UpdateUserRequest = ApiSchema<'UpdateUserRequest'>
export type AddOrganisationAdminRequest = ApiSchema<'AddOrganisationAdminRequest'>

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

/**
 * Where a user list reads and writes: the signed-in Org Admin's own organisation (`ownUsers`), or one organisation
 * the Super Admin has open (`organisationUsers`). Both answer the same shapes (specs/users.md).
 */
export interface UserSource {
  list: (query: UserListQuery) => Promise<UserList>
  get: (userId: string) => Promise<User>
  /** The second source always creates an Org Admin, whatever `roles` says. */
  create: (request: CreateUserRequest) => Promise<UserWithPassword>
  /** Missing where users are not edited (the Super Admin leaves names and roles to the organisation). */
  update?: (userId: string, request: UpdateUserRequest) => Promise<User>
  runAction: (
    userId: string,
    action: UserAction,
    rowVersion: number | string,
  ) => Promise<User | UserWithPassword>
}
