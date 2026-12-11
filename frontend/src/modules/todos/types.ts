import type { ApiSchema } from '@/shared/api/types'

/** The to-do types come from the API contract (docs/frontend.md). */
export type Todo = ApiSchema<'TodoResponse'>
export type TodoList = ApiSchema<'PagedResponseOfTodoResponse'>

/** The codes the API sends (specs/todos.md, Demo v1). */
export const todoStatuses = ['open', 'done', 'dismissed'] as const
export type TodoStatus = (typeof todoStatuses)[number]

export interface TodoListQuery {
  page?: number
  pageSize?: number
  status?: string
  priority?: string
  sort?: string
}
