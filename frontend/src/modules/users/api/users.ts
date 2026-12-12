import { http } from '@/shared/api/http'

import type {
  CreateUserRequest,
  UpdateUserRequest,
  User,
  UserAction,
  UserList,
  UserListQuery,
  UserWithPassword,
} from '../types'

const base = '/api/users'
const one = (id: string) => `${base}/${encodeURIComponent(id)}`

/** The users of the signed-in Org Admin's organisation (FR-U1). */
export async function listUsers(query: UserListQuery): Promise<UserList> {
  const { data } = await http.get<UserList>(base, { params: query })
  return data
}

/** One user of the organisation (FR-U1). */
export async function getUser(userId: string): Promise<User> {
  const { data } = await http.get<User>(one(userId))
  return data
}

/** A new user and their temporary password, shown once (FR-U1). */
export async function createUser(request: CreateUserRequest): Promise<UserWithPassword> {
  const { data } = await http.post<UserWithPassword>(base, request)
  return data
}

/** Edits the user's fields and roles, with the version read (409 when it changed since). */
export async function updateUser(userId: string, request: UpdateUserRequest): Promise<User> {
  const { data } = await http.put<User>(one(userId), request)
  return data
}

/**
 * Disables or enables the user, or gives them a new temporary password (FR-U1), with the version read. A reset
 * answers the user and the password; the other two the user.
 */
export async function runUserAction(
  userId: string,
  action: UserAction,
  rowVersion: number | string,
): Promise<User | UserWithPassword> {
  const { data } = await http.post<User | UserWithPassword>(`${one(userId)}/${action}`, {
    rowVersion,
  })
  return data
}
