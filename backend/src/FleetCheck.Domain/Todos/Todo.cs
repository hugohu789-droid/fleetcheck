using FleetCheck.Domain.Common;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Todos;

/// <summary>A to-do's state (FR-R2).</summary>
public enum TodoStatus
{
    Open,
    Done,
    Dismissed,
}

/// <summary>A to-do's priority (FR-R2).</summary>
public enum TodoPriority
{
    High,
    Normal,
    Low,
}

/// <summary>Where a to-do came from (FR-R1); Demo v1 makes them from due items only.</summary>
public enum TodoSource
{
    DueItem,
    Manual,
}

/// <summary>
/// A to-do of the organisation (FR-R1 to FR-R3; specs/todos.md, Demo v1). Demo v1's are made, updated and closed by
/// <see cref="TodoRules"/> from a vehicle's due items, and closed by people with <see cref="MarkDone"/> and
/// <see cref="Dismiss"/>.
/// </summary>
/// <remarks>
/// A to-do from a due item belongs to its vehicle, obligation and limit: the item's due date, or its RUC end reading
/// (<see cref="DueOdometerKm"/>). While open it follows the item; once closed it keeps the limit it was closed at, so a
/// new limit gets a new to-do and the same limit does not (specs/todos.md, Demo v1, decided while building task 4).
/// </remarks>
public sealed class Todo : Entity, ITenantOwned
{
    internal Todo(Guid vehicleId, ObligationCode obligation, string title, TodoPriority priority, DateOnly dueDate, int? dueOdometerKm)
    {
        VehicleId = vehicleId;
        ObligationCode = obligation;
        Source = TodoSource.DueItem;
        Status = TodoStatus.Open;
        Title = title;
        Priority = priority;
        DueDate = dueDate;
        DueOdometerKm = dueOdometerKm;
    }

    // For EF Core, which sets the stored values.
    private Todo()
    {
        Title = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid VehicleId { get; private set; }

    /// <summary>The due item's obligation.</summary>
    public ObligationCode ObligationCode { get; private set; }

    public TodoSource Source { get; private set; }

    public string Title { get; private set; }

    public TodoPriority Priority { get; private set; }

    public TodoStatus Status { get; private set; }

    /// <summary>The item's due date; for an item with only a distance limit, the day the to-do was opened.</summary>
    public DateOnly DueDate { get; private set; }

    /// <summary>The item's RUC end reading; null for an item with a date limit.</summary>
    public int? DueOdometerKm { get; private set; }

    /// <summary>Who closed it; null while open, and when the system closed it (FR-R3).</summary>
    public Guid? CompletedBy { get; private set; }

    /// <summary>When it was closed; null while open.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Closed by a person, as opposed to by the system.</summary>
    public bool ClosedByPerson => Status != TodoStatus.Open && CompletedBy is not null;

    /// <summary>A person marks the to-do done.</summary>
    /// <exception cref="InvalidOperationException">It is not open.</exception>
    public void MarkDone(Guid userId, DateTimeOffset now) => Close(TodoStatus.Done, userId, now);

    /// <summary>A person dismisses the to-do.</summary>
    /// <exception cref="InvalidOperationException">It is not open.</exception>
    public void Dismiss(Guid userId, DateTimeOffset now) => Close(TodoStatus.Dismissed, userId, now);

    /// <summary>Whether the to-do is for this limit: the same RUC end reading, or the same due date.</summary>
    internal bool IsFor(DueItemResult item) =>
        item.DueOdometerKm is { } km ? DueOdometerKm == km : DueOdometerKm is null && DueDate == item.DueDate;

    /// <summary>An open to-do takes the item's new state: status, limit, plate.</summary>
    internal void Follow(string title, TodoPriority priority, DateOnly dueDate, int? dueOdometerKm)
    {
        Title = title;
        Priority = priority;
        DueDate = dueDate;
        DueOdometerKm = dueOdometerKm;
    }

    /// <summary>The system closes the to-do: done when the item was met (FR-R3), dismissed when it no longer applies.</summary>
    internal void CloseBySystem(TodoStatus status, DateTimeOffset now) => Close(status, null, now);

    private void Close(TodoStatus status, Guid? userId, DateTimeOffset now)
    {
        if (Status != TodoStatus.Open)
        {
            throw new InvalidOperationException("Only an open to-do can be closed.");
        }

        Status = status;
        CompletedBy = userId;
        CompletedAt = now;
    }
}
