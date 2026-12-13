using System.Globalization;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Todos;

/// <summary>
/// To-dos from due items (FR-R1, FR-R3; specs/todos.md, Demo v1): which of a vehicle's to-dos to open, update and close
/// after its due items were recalculated. Pure: the date and time come in.
/// </summary>
public static class TodoRules
{
    /// <summary>
    /// Brings one vehicle's to-dos in line with its due items. Updates and closes <paramref name="todos"/> in place and
    /// answers the to-dos to add.
    /// </summary>
    /// <param name="vehicleId">The vehicle.</param>
    /// <param name="plate">Its plate, for the titles.</param>
    /// <param name="archived">An archived vehicle gets no to-dos, and its open ones are dismissed.</param>
    /// <param name="items">Its due items as just calculated.</param>
    /// <param name="todos">All its to-dos from due items, open and closed.</param>
    /// <param name="today">The organisation's today: the due date of a to-do for a distance limit.</param>
    /// <param name="now">When a to-do the system closes is closed.</param>
    public static IReadOnlyList<Todo> Reconcile(
        Guid vehicleId,
        string plate,
        bool archived,
        IReadOnlyList<DueItemResult> items,
        IReadOnlyList<Todo> todos,
        DateOnly today,
        DateTimeOffset now)
    {
        var added = new List<Todo>();
        foreach (var obligation in items.Select(i => i.Rule.Obligation).Concat(todos.Select(t => t.ObligationCode).OfType<ObligationCode>()).Distinct())
        {
            var item = archived ? null : items.SingleOrDefault(i => i.Rule.Obligation == obligation);
            var open = todos.SingleOrDefault(t => t.ObligationCode == obligation && t.Status == TodoStatus.Open);

            if (item is null || item.Status == DueItemStatus.MissingData)
            {
                // The obligation no longer applies, its data is missing, or the vehicle is archived: nothing is due.
                open?.CloseBySystem(TodoStatus.Dismissed, now);
            }
            else if (item.Status == DueItemStatus.Ok)
            {
                // Met by a record or a reading (FR-R3).
                open?.CloseBySystem(TodoStatus.Done, now);
            }
            else if (open is not null)
            {
                // Due soon to overdue, or a new limit: the same to-do follows the item.
                // A distance limit keeps the day the to-do was opened as its due date.
                open.Follow(Title(item, plate), Priority(item), item.DueDate ?? open.DueDate, item.DueOdometerKm);
            }
            else if (!todos.Any(t => t.ObligationCode == obligation && t.ClosedByPerson && t.IsFor(item)))
            {
                // A to-do a person closed stays closed for its limit; a new limit, or none closed, gets a new one.
                added.Add(new Todo(vehicleId, obligation, Title(item, plate), Priority(item), item.DueDate ?? today, item.DueOdometerKm));
            }
        }

        return added;
    }

    /// <summary>High when the item makes the vehicle not road legal (FR-V7), otherwise normal.</summary>
    public static TodoPriority Priority(DueItemResult item) =>
        item.Status == DueItemStatus.Overdue && ComplianceEngine.IsCritical(item.Rule.Obligation) ? TodoPriority.High : TodoPriority.Normal;

    /// <summary>"WoF due 5 January 2027 for ABC123", or "RUC due at 250,000 km for ABC123".</summary>
    public static string Title(DueItemResult item, string plate) =>
        item.DueOdometerKm is { } km
            ? string.Create(CultureInfo.InvariantCulture, $"{item.Rule.ShortName} due at {km:N0} km for {plate}")
            : $"{item.Rule.ShortName} due {ComplianceEngine.Format(item.DueDate!.Value)} for {plate}"; // Due soon and overdue items have a limit.
}
