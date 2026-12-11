import { http } from '@/shared/api/http'

import type { Todo, TodoList, TodoListQuery } from '../types'

const path = (todoId: string) => `/api/todos/${encodeURIComponent(todoId)}`

/** One page of the organisation's to-dos, open ones unless asked otherwise (specs/todos.md, Demo v1). */
export async function listTodos(query: TodoListQuery): Promise<TodoList> {
  const { data } = await http.get<TodoList>('/api/todos', { params: query })
  return data
}

/** Marks an open to-do done, with the row version read; answers the to-do as it is now. */
export async function markTodoDone(todo: Pick<Todo, 'id' | 'rowVersion'>): Promise<Todo> {
  const { data } = await http.post<Todo>(`${path(todo.id)}/done`, { rowVersion: todo.rowVersion })
  return data
}

/** Dismisses an open to-do, with the row version read; answers the to-do as it is now. */
export async function dismissTodo(todo: Pick<Todo, 'id' | 'rowVersion'>): Promise<Todo> {
  const { data } = await http.post<Todo>(`${path(todo.id)}/dismiss`, {
    rowVersion: todo.rowVersion,
  })
  return data
}
