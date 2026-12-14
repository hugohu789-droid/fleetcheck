using FleetCheck.Application.Common;
using FleetCheck.Domain.Todos;

namespace FleetCheck.Application.Todos;

/// <summary>A to-do (specs/todos.md, 7.2; Demo v1).</summary>
/// <param name="Source"><c>due_item</c>, <c>failed_inspection</c>, <c>service</c>, <c>driver_licence</c> or <c>manual</c>.</param>
/// <param name="Vehicle">Null for a driver's licence.</param>
/// <param name="Driver">For a driver's licence only.</param>
/// <param name="Priority"><c>high</c>, <c>normal</c> or <c>low</c>.</param>
/// <param name="Status"><c>open</c>, <c>done</c> or <c>dismissed</c>.</param>
/// <param name="Assignee">Always null in Demo v1: assignees come later.</param>
/// <param name="CompletedBy">Who closed it; null while open and when the system closed it (FR-R3).</param>
/// <param name="RowVersion">The row's version; done and dismiss send back the one read, and a stale one gets 409.</param>
public sealed record TodoResponse(
    Guid Id,
    string Title,
    string Source,
    string Priority,
    string Status,
    DateOnly DueDate,
    TodoVehicleResponse? Vehicle,
    TodoDriverResponse? Driver,
    TodoPersonResponse? Assignee,
    TodoPersonResponse? CompletedBy,
    DateTimeOffset? CompletedAt,
    uint RowVersion);

public sealed record TodoVehicleResponse(Guid Id, string Plate, bool AssignedToMe);

/// <param name="IsMe">The driver linked to the signed-in user, who may close it.</param>
public sealed record TodoDriverResponse(Guid Id, string Name, bool IsMe);

public sealed record TodoPersonResponse(Guid Id, string DisplayName);

/// <summary>The query of <c>GET /api/todos</c> (specs/todos.md, Demo v1).</summary>
public sealed record ListTodosRequest
{
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    /// <summary>The sort fields; <c>-field</c> sorts descending.</summary>
    public static IReadOnlyList<string> SortFields { get; } = ["dueDate", "priority", "completedAt"];

    /// <summary>The page number, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>To-dos per page, 1 to 100.</summary>
    public int PageSize { get; init; } = DefaultPageSize;

    /// <summary><c>open</c>, <c>done</c> or <c>dismissed</c>.</summary>
    public string Status { get; init; } = "open";

    /// <summary><c>high</c>, <c>normal</c> or <c>low</c>; all when left out.</summary>
    public string? Priority { get; init; }

    /// <summary><c>dueDate</c>, <c>priority</c> (high first) or <c>completedAt</c>, each with a leading <c>-</c> for descending.</summary>
    public string Sort { get; init; } = "dueDate";
}

/// <summary>The body of <c>POST /api/todos/{id}/done</c> and <c>/dismiss</c>.</summary>
/// <param name="RowVersion">The version read; a stale one gets 409.</param>
public sealed record CloseTodoRequest(uint? RowVersion);

/// <summary>The to-dos of the vehicles and licences the caller may see (specs/roles-and-permissions.md, 3.6). Implemented in Infrastructure.</summary>
public interface ITodos
{
    /// <summary>One page of the to-dos the caller sees, and how many match in all.</summary>
    Task<(IReadOnlyList<TodoResponse> Items, int Total)> ListAsync(ListTodosRequest request, CancellationToken cancellationToken);

    /// <summary>A person closes an open to-do as done or dismissed, and gets it back.</summary>
    /// <exception cref="NotFoundException">No such to-do the caller sees.</exception>
    /// <exception cref="ForbiddenException">It is of a vehicle not assigned to a caller who does not edit vehicles, or of another driver's licence and they do not edit drivers.</exception>
    /// <exception cref="ConflictException">It changed since the version read, or is no longer open.</exception>
    Task<TodoResponse> CloseAsync(Guid id, TodoStatus status, uint rowVersion, CancellationToken cancellationToken);
}

/// <summary>Use case for <c>GET /api/todos</c>.</summary>
public sealed class ListTodos(ITodos todos, ICurrentUser user)
{
    public async Task<PagedResponse<TodoResponse>> ExecuteAsync(ListTodosRequest request, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        var (items, total) = await todos.ListAsync(request, cancellationToken);
        return new PagedResponse<TodoResponse>(items, total, request.Page, request.PageSize);
    }
}

/// <summary>Use case for <c>POST /api/todos/{id}/done</c> and <c>/dismiss</c>.</summary>
public sealed class CloseTodo(ITodos todos, ICurrentUser user)
{
    public Task<TodoResponse> ExecuteAsync(Guid id, TodoStatus status, CloseTodoRequest request, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return todos.CloseAsync(id, status, request.RowVersion!.Value, cancellationToken); // Required by the validator.
    }
}
