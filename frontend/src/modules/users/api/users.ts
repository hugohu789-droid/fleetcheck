import { http } from '@/shared/api/http'

import type {
  AddOrganisationAdminRequest,
  User,
  UserList,
  UserSource,
  UserWithPassword,
} from '../types'

// The reads and the actions are the same under both paths; only creating and editing differ.
function usersAt(base: string): Pick<UserSource, 'list' | 'get' | 'runAction'> {
  const one = (id: string) => `${base}/${encodeURIComponent(id)}`
  return {
    list: async (query) => (await http.get<UserList>(base, { params: query })).data,
    get: async (userId) => (await http.get<User>(one(userId))).data,
    // A reset answers the user and the password; the other two the user.
    runAction: async (userId, action, rowVersion) =>
      (await http.post<User | UserWithPassword>(`${one(userId)}/${action}`, { rowVersion })).data,
  }
}

/** The signed-in Org Admin's own organisation's users (FR-U1). */
export const ownUsers: UserSource = {
  ...usersAt('/api/users'),
  create: async (request) => (await http.post<UserWithPassword>('/api/users', request)).data,
  update: async (userId, request) =>
    (await http.put<User>(`/api/users/${encodeURIComponent(userId)}`, request)).data,
}

/** One organisation's users, for the Super Admin (specs/users.md, task 3): adding one always makes an Org Admin. */
export function organisationUsers(organisationId: string): UserSource {
  const base = `/api/platform/organisations/${encodeURIComponent(organisationId)}/users`
  return {
    ...usersAt(base),
    create: async ({ email, displayName, phone, jobTitle }) => {
      const request: AddOrganisationAdminRequest = { email, displayName, phone, jobTitle }
      return (await http.post<UserWithPassword>(base, request)).data
    },
  }
}
