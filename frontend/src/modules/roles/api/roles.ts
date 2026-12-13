import { http } from '@/shared/api/http'

import type {
  CreateRoleRequest,
  PermissionMenu,
  Role,
  RoleTemplate,
  SaveRoleRequest,
} from '../types'

const roleAt = (id: string) => `/api/roles/${encodeURIComponent(id)}`
const templateAt = (id: string) => `/api/platform/role-templates/${encodeURIComponent(id)}`

/** GET /api/permissions: every permission, by menu. */
export const listPermissions = async () =>
  (await http.get<PermissionMenu[]>('/api/permissions')).data

/** The signed-in user's organisation's roles (specs/roles-and-permissions.md, 3.5). */
export const listRoles = async () => (await http.get<Role[]>('/api/roles')).data
export const getRole = async (id: string) => (await http.get<Role>(roleAt(id))).data
export const createRole = async (request: CreateRoleRequest) =>
  (await http.post<Role>('/api/roles', request)).data
export const updateRole = async (id: string, request: SaveRoleRequest) =>
  (await http.put<Role>(roleAt(id), request)).data
export const setRoleStatus = async (role: Role, action: 'disable' | 'enable') =>
  (await http.post<Role>(`${roleAt(role.id)}/${action}`, { rowVersion: role.rowVersion })).data

/** The role templates, for the Super Admin (3.4). */
export const listTemplates = async () =>
  (await http.get<RoleTemplate[]>('/api/platform/role-templates')).data
export const getTemplate = async (id: string) => (await http.get<RoleTemplate>(templateAt(id))).data
export const updateTemplate = async (id: string, request: SaveRoleRequest) =>
  (await http.put<RoleTemplate>(templateAt(id), request)).data
