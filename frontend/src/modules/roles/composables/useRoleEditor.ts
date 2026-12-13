import { useLoad } from '@/shared/composables/useLoad'

import { getRole, getTemplate, listPermissions } from '../api/roles'
import { copyablePermissions, organisationMenus } from '../permissions'
import { newRoleId, type PermissionMenu, type Role, type RoleTemplate } from '../types'

/** What the editor opens: the menus, and the role or template, or for a new role what it starts from. */
export interface EditorData {
  menus: PermissionMenu[]
  role: Role | null
  template: RoleTemplate | null
  /** The role a new one is copied from. */
  copiedFrom: string | null
  name: string
  permissions: string[]
}

/** One role, one template, or a new role, optionally a copy of `copyOf`, with the permission catalogue. */
export function useRoleEditor(roleId: string, templates: boolean, copyOf?: string) {
  return useLoad<EditorData>(async () => {
    const isNew = roleId === newRoleId && !templates
    const readId = isNew ? copyOf : roleId
    const [catalogue, read] = await Promise.all([
      listPermissions(),
      readId ? (templates ? getTemplate(readId) : getRole(readId)) : null,
    ])
    const menus = organisationMenus(catalogue)
    if (isNew) {
      return {
        menus,
        role: null,
        template: null,
        copiedFrom: read?.name ?? null,
        name: '',
        permissions: copyablePermissions(read?.permissions ?? [], menus),
      }
    }
    return {
      menus,
      role: templates ? null : (read as Role),
      template: templates ? (read as RoleTemplate) : null,
      copiedFrom: null,
      name: read!.name, // roleId is set here, so it was read.
      permissions: [...read!.permissions], // As above.
    }
  })
}
