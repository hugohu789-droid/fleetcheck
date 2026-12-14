using FleetCheck.Application.Common;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Drivers;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Todos;

/// <summary>
/// The to-dos of specs/todos.md, Demo v1. Every to-do is read through the tenant filter (SPEC 7.1 rule 3), so another
/// organisation's gets the same 404 as a made-up ID (rule 7) and is never changed. So does one of a vehicle the user may
/// not see (<see cref="VisibleVehicles"/>).
/// </summary>
/// <remarks>
/// Done and dismiss use optimistic concurrency, as the vehicle writes: the version read must be the stored one, and
/// the UPDATE matches it (xmin), so a close that committed in between gets 409, as does a to-do no longer open.
/// A close also takes the vehicle's row lock (for a licence, the driver's) (<c>FOR UPDATE</c>) that <see cref="Compliance.ComplianceRecalculation"/>
/// holds while it reconciles the vehicle's to-dos (docs/process.md: every write path to the same rows). The two take
/// turns, so a close never commits between a recalculation reading the to-dos and saving them, which would give the
/// recalculation a concurrency failure; the close reads the to-do after the lock, as the recalculation left it.
/// </remarks>
internal sealed partial class TodoQueries(
    FleetCheckDbContext db,
    VisibleVehicles visible,
    ICurrentUser currentUser,
    TimeProvider time,
    ILogger<TodoQueries> logger) : ITodos
{
    public async Task<(IReadOnlyList<TodoResponse> Items, int Total)> ListAsync(
        ListTodosRequest request, CancellationToken cancellationToken)
    {
        var status = ApiCodes.Parse<TodoStatus>(request.Status)!.Value; // Checked by the validator.
        var todos = visible.Todos.AsNoTracking().Where(t => t.Status == status);
        if (ApiCodes.Parse<TodoPriority>(request.Priority) is { } priority)
        {
            todos = todos.Where(t => t.Priority == priority);
        }

        var total = await todos.CountAsync(cancellationToken);
        var descending = request.Sort.StartsWith('-');
        // Priority is stored as text, which would sort alphabetically, so it is ranked: ascending is high first. Ties go
        // by due date, then ID, for a stable page order.
        var sorted = (request.Sort.TrimStart('-'), descending) switch
        {
            ("priority", false) => todos.OrderBy(t => t.Priority == TodoPriority.High ? 0 : t.Priority == TodoPriority.Normal ? 1 : 2).ThenBy(t => t.DueDate),
            ("priority", true) => todos.OrderByDescending(t => t.Priority == TodoPriority.High ? 0 : t.Priority == TodoPriority.Normal ? 1 : 2).ThenBy(t => t.DueDate),
            ("completedAt", false) => todos.OrderBy(t => t.CompletedAt).ThenBy(t => t.DueDate),
            ("completedAt", true) => todos.OrderByDescending(t => t.CompletedAt).ThenBy(t => t.DueDate),
            (_, false) => todos.OrderBy(t => t.DueDate),
            (_, true) => todos.OrderByDescending(t => t.DueDate),
        };

        var page = await sorted.ThenBy(t => t.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(t => new { Todo = t, RowVersion = EF.Property<uint>(t, AuditColumns.RowVersion) })
            .ToListAsync(cancellationToken);
        var responses = await ToResponsesAsync(page.Select(p => (p.Todo, p.RowVersion)).ToList(), cancellationToken);
        return (responses, total);
    }

    public async Task<TodoResponse> CloseAsync(
        Guid id, TodoStatus status, uint rowVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var about = await visible.Todos.Where(t => t.Id == id).Select(t => new { t.VehicleId, t.DriverId })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("To-do", id);
        if (about.VehicleId is { } ofVehicle)
        {
            await visible.LockAsync(ofVehicle, cancellationToken);
        }
        else
        {
            await db.LockDriverAsync(about.DriverId!.Value, cancellationToken); // A to-do has one or the other.
        }

        // Asked again under the lock, so what changed while this waited counts. The vehicle's lock is taken by ending an
        // assignment and archiving the vehicle too, but not by archiving or unlinking a driver: a vehicle's to-do closed
        // at that moment may still go through, and the next request sees the change. A licence's to-do has the driver's
        // row locked, which archiving and unlinking wait for.
        var todo = await visible.Todos.SingleOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException("To-do", id);
        if (about.VehicleId is { } vehicleId)
        {
            await visible.EnsureMayHandleAsync(vehicleId, cancellationToken);
        }
        else
        {
            await visible.EnsureMayHandleLicenceAsync(about.DriverId!.Value, cancellationToken); // As above.
        }

        // A stale copy, or one no longer open (closed since it was read, which gave it a new version), gets 409.
        if (db.Entry(todo).Property<uint>(AuditColumns.RowVersion).CurrentValue != rowVersion || todo.Status != TodoStatus.Open)
        {
            LogConflict(logger, id);
            throw new ConflictException("To-do", id);
        }

        var userId = currentUser.UserId ?? throw new InvalidOperationException("Closing a to-do needs a signed-in user.");
        if (status == TodoStatus.Done)
        {
            todo.MarkDone(userId, time.GetUtcNow());
        }
        else
        {
            todo.Dismiss(userId, time.GetUtcNow());
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Closed, or followed by a recalculation, between the load and the save.
            LogConflict(logger, id);
            throw new ConflictException("To-do", id);
        }

        var saved = db.Entry(todo).Property<uint>(AuditColumns.RowVersion).CurrentValue;
        return (await ToResponsesAsync([(todo, saved)], cancellationToken)).Single();
    }

    private async Task<IReadOnlyList<TodoResponse>> ToResponsesAsync(
        IReadOnlyList<(Todo Todo, uint RowVersion)> todos, CancellationToken cancellationToken)
    {
        // Through the same filters as the to-dos themselves.
        var vehicleIds = todos.Select(t => t.Todo.VehicleId).OfType<Guid>().Distinct().ToList();
        var assignedToMe = await visible.AssignedToMe.Where(a => vehicleIds.Contains(a.VehicleId)).Select(a => a.VehicleId).ToListAsync(cancellationToken);
        var plates = await visible.Vehicles.AsNoTracking()
            .Where(v => vehicleIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.Plate, cancellationToken);
        var driverIds = todos.Select(t => t.Todo.DriverId).OfType<Guid>().Distinct().ToList();
        var mine = visible.MyDriver;
        var drivers = await visible.DriversWithVisibleLicence.AsNoTracking()
            .Where(d => driverIds.Contains(d.Id))
            .Select(d => new TodoDriverResponse(d.Id, d.Name, mine.Any(m => m.Id == d.Id)))
            .ToDictionaryAsync(d => d.Id, cancellationToken);
        var userIds = todos.Where(t => t.Todo.CompletedBy is not null).Select(t => t.Todo.CompletedBy!.Value).Distinct().ToList();
        var names = await db.Set<AppUser>().AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

        return todos.Select(t => new TodoResponse(
            t.Todo.Id,
            t.Todo.Title,
            ApiCodes.Of(t.Todo.Source),
            ApiCodes.Of(t.Todo.Priority),
            ApiCodes.Of(t.Todo.Status),
            t.Todo.DueDate,
            t.Todo.VehicleId is { } vehicle && plates.TryGetValue(vehicle, out var plate) ? new TodoVehicleResponse(vehicle, plate, assignedToMe.Contains(vehicle)) : null,
            t.Todo.DriverId is { } driver ? drivers.GetValueOrDefault(driver) : null,
            null,
            t.Todo.CompletedBy is { } by && names.TryGetValue(by, out var name) ? new TodoPersonResponse(by, name) : null,
            t.Todo.CompletedAt,
            t.RowVersion)).ToList();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Closing to-do {TodoId} refused: it changed or was closed after it was read")]
    private static partial void LogConflict(ILogger logger, Guid todoId);
}
