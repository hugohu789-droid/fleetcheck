import type { ApiSchema } from '@/shared/api/types'

/** The role types come from the API contract (docs/frontend.md). */
export type Role = ApiSchema<'RoleResponse'>
export type RoleTemplate = ApiSchema<'RoleTemplateResponse'>
export type PermissionMenu = ApiSchema<'PermissionMenuResponse'>
export type PermissionFunction = ApiSchema<'PermissionResponse'>
export type SaveRoleRequest = ApiSchema<'UpdateRoleRequest'>

/** The API's limit on a role's name (specs/roles-and-permissions.md, 3.5). */
export const nameMaxLength = 50

/** The `:roleId` of the page that makes a new role. */
export const newRoleId = 'new'
