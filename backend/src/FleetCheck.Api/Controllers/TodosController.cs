using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Todos;
using FleetCheck.Domain.Todos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// The to-dos of the signed-in user's organisation (FR-R1 to FR-R3; specs/todos.md, Demo v1). The organisation is the
/// token's; a platform user gets 403.
/// </summary>
[ApiController]
[Route("api/todos")]
[Produces("application/json")]
public sealed class TodosController(ListTodos listTodos, CloseTodo closeTodo) : ControllerBase
{
    /// <summary>One page of the to-dos, open ones by default, sorted by due date.</summary>
    [Authorize(Policy = Permissions.TodoRead)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<TodoResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<PagedResponse<TodoResponse>>> List([FromQuery] ListTodosRequest request, CancellationToken cancellationToken) =>
        Ok(await listTodos.ExecuteAsync(request, cancellationToken));

    /// <summary>Mark an open to-do done, with the row version read; 409 when it changed or was closed since, 404 for another organisation's.</summary>
    [Authorize(Policy = Permissions.TodoWrite)]
    [HttpPost("{id:guid}/done")]
    [ProducesResponseType<TodoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TodoResponse>> Done(Guid id, CloseTodoRequest request, CancellationToken cancellationToken) =>
        Ok(await closeTodo.ExecuteAsync(id, TodoStatus.Done, request, cancellationToken));

    /// <summary>Dismiss an open to-do, with the row version read; it stays dismissed for its due date or end reading.</summary>
    [Authorize(Policy = Permissions.TodoWrite)]
    [HttpPost("{id:guid}/dismiss")]
    [ProducesResponseType<TodoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TodoResponse>> Dismiss(Guid id, CloseTodoRequest request, CancellationToken cancellationToken) =>
        Ok(await closeTodo.ExecuteAsync(id, TodoStatus.Dismissed, request, cancellationToken));
}
