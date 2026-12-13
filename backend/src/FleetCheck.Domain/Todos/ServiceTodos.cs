using System.Globalization;
using FleetCheck.Domain.Compliance;

namespace FleetCheck.Domain.Todos;

/// <summary>When the vehicle's latest service says the next one is: by a date, a reading, both or neither.</summary>
public sealed record NextService(DateOnly? Date, int? Km);

/// <summary>
/// The to-do of the next service (specs/maintenance-and-usage.md, "Vehicle log", task 2): at most one open for each
/// vehicle. Typed in by people, not an obligation, so it never touches a due item or the compliance status. Pure: the
/// date and the time come in.
/// </summary>
public static class ServiceTodos
{
    /// <summary>Updates and closes <paramref name="todos"/> in place and answers the to-do to add, if any.</summary>
    /// <param name="vehicleId">The vehicle.</param>
    /// <param name="plate">Its plate, for the title.</param>
    /// <param name="archived">An archived vehicle gets no to-do, and its open one is dismissed.</param>
    /// <param name="next">From its latest service; null when it has no service entry.</param>
    /// <param name="latestReadingKm">Its latest reading; null when it has none, and then a reading limit waits.</param>
    /// <param name="todos">All its service to-dos, open and closed.</param>
    /// <param name="today">The organisation's today.</param>
    /// <param name="now">When a to-do the system closes is closed.</param>
    public static IReadOnlyList<Todo> Reconcile(
        Guid vehicleId,
        string plate,
        bool archived,
        NextService? next,
        int? latestReadingKm,
        IReadOnlyList<Todo> todos,
        DateOnly today,
        DateTimeOffset now)
    {
        var open = todos.SingleOrDefault(t => t.Status == TodoStatus.Open);
        if (archived || next is null)
        {
            // No service entry is left (the only one was removed): there is nothing to be reminded of.
            open?.CloseBySystem(TodoStatus.Dismissed, now);
            return [];
        }

        // Each limit on its own; a date is never compared with a distance (FR-C3a).
        var byDate = next.Date is { } date ? ComplianceEngine.DateStatus(date, today) : DueItemStatus.Ok;
        var byKm = next.Km is { } km && latestReadingKm is { } reading ? ComplianceEngine.DistanceStatus(km, reading) : DueItemStatus.Ok;
        if (byDate == DueItemStatus.Ok && byKm == DueItemStatus.Ok)
        {
            // A newer service, or the same one with later limits.
            open?.CloseBySystem(TodoStatus.Done, now);
            return [];
        }

        var priority = byDate == DueItemStatus.Overdue || byKm == DueItemStatus.Overdue ? TodoPriority.High : TodoPriority.Normal;

        // Named after the limit that opened it: the one passed, or else the one that is near; the date when both are.
        var named = byDate == DueItemStatus.Ok || (byKm == DueItemStatus.Overdue && byDate != DueItemStatus.Overdue) ? next.Km : null;
        var title = named is { } limit
            ? string.Create(CultureInfo.InvariantCulture, $"Service due at {limit:N0} km for {plate}")
            : $"Service due {ComplianceEngine.Format(next.Date!.Value)} for {plate}"; // Not null: its status is not Ok.

        if (open is not null && open.IsFor(next))
        {
            open.Follow(title, priority, open.DueDate, next.Km);
            return [];
        }

        // A newer service whose own next one is near too: the old to-do is done, and this one starts.
        open?.CloseBySystem(TodoStatus.Done, now);
        return todos.Any(t => t.ClosedByPerson && t.IsFor(next))
            ? []
            : [Todo.ForService(vehicleId, title, priority, next.Date ?? today, next.Km)];
    }
}
