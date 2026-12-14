using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Drivers;

namespace FleetCheck.Domain.Todos;

/// <summary>
/// The to-do of a driver's licence (specs/vehicles.md, "Driver licences and their reminder"): at most one open for each
/// driver, from the day the licence can be renewed. Pure: the date and the time come in.
/// </summary>
public static class LicenceTodos
{
    /// <summary>Updates and closes <paramref name="todos"/> in place and answers the to-do to add, if any.</summary>
    /// <param name="driver">An archived one gets no to-do, and their open one is dismissed.</param>
    /// <param name="todos">All the driver's licence to-dos, open and closed.</param>
    /// <param name="today">The organisation's today.</param>
    /// <param name="now">When a to-do the system closes is closed.</param>
    public static IReadOnlyList<Todo> Reconcile(Driver driver, IReadOnlyList<Todo> todos, DateOnly today, DateTimeOffset now)
    {
        var open = todos.SingleOrDefault(t => t.Status == TodoStatus.Open);
        if (driver.Status == DriverStatus.Archived || driver.LicenceExpiresOn is not { } expiresOn)
        {
            open?.CloseBySystem(TodoStatus.Dismissed, now);
            return [];
        }

        var status = DriverLicence.StatusOf(expiresOn, today);
        if (status == LicenceStatus.Ok)
        {
            open?.CloseBySystem(TodoStatus.Done, now); // Renewed.
            return [];
        }

        var priority = status switch
        {
            LicenceStatus.Overdue => TodoPriority.High,
            LicenceStatus.DueSoon => TodoPriority.Normal,
            _ => TodoPriority.Low,
        };
        var title = $"Driver licence of {driver.Name} {(status == LicenceStatus.Overdue ? "expired" : "expires")} on {ComplianceEngine.Format(expiresOn)}";
        if (open is not null)
        {
            open.Follow(title, priority, expiresOn, null);
            return [];
        }

        // Each status has its own priority, so the priority a to-do was closed at says the status it was closed in: one
        // dismissed when the licence could be renewed comes back when it is due soon.
        return todos.Any(t => t.ClosedByPerson && t.DueDate == expiresOn && t.Priority == priority)
            ? []
            : [Todo.ForLicence(driver.Id, title, priority, expiresOn)];
    }
}
