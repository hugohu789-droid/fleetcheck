using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Todos;

/// <summary>A WoF or CoF record as <see cref="FailedInspectionTodos"/> reads it.</summary>
/// <param name="EnteredAt">When it was added to FleetCheck, which can be later than the inspection.</param>
public sealed record InspectionFacts(ObligationCode Obligation, DateOnly IssuedOn, bool Failed, DateTimeOffset EnteredAt);

/// <summary>
/// To-dos from failed inspections (specs/maintenance-and-usage.md, "Vehicle log", task 1): at most one open for each
/// vehicle and obligation, until a pass. Pure: the time comes in.
/// </summary>
public static class FailedInspectionTodos
{
    /// <summary>Updates and closes <paramref name="todos"/> in place and answers the to-dos to add.</summary>
    /// <param name="vehicleId">The vehicle.</param>
    /// <param name="plate">Its plate, for the titles.</param>
    /// <param name="archived">An archived vehicle gets no to-dos, and its open ones are dismissed.</param>
    /// <param name="inspections">Its WoF and CoF records, in the order they were entered.</param>
    /// <param name="todos">All its to-dos from failed inspections, open and closed.</param>
    /// <param name="now">When a to-do the system closes is closed.</param>
    public static IReadOnlyList<Todo> Reconcile(
        Guid vehicleId,
        string plate,
        bool archived,
        IReadOnlyList<InspectionFacts> inspections,
        IReadOnlyList<Todo> todos,
        DateTimeOffset now)
    {
        var added = new List<Todo>();
        foreach (var rule in new[] { ComplianceRules.NzWof, ComplianceRules.NzCof })
        {
            var ofThis = inspections.Where(i => i.Obligation == rule.Obligation).ToList();
            var open = todos.SingleOrDefault(t => t.ObligationCode == rule.Obligation && t.Status == TodoStatus.Open);

            // The latest failure; of two on one day, the one entered last (the sort keeps their order).
            var failure = ofThis.Where(i => i.Failed).OrderBy(i => i.IssuedOn).LastOrDefault();

            if (archived)
            {
                open?.CloseBySystem(TodoStatus.Dismissed, now);
            }
            else if (failure is null || ofThis.Any(i => !i.Failed && i.IssuedOn >= failure.IssuedOn))
            {
                // Passed that day or later.
                open?.CloseBySystem(TodoStatus.Done, now);
            }
            else
            {
                var title = $"{rule.ShortName} failed on {ComplianceEngine.Format(failure.IssuedOn)} for {plate}";
                if (open is not null)
                {
                    open.Follow(title, TodoPriority.High, failure.IssuedOn, null);
                }
                else if (!todos.Any(t => t.ObligationCode == rule.Obligation && t.ClosedByPerson && t.CompletedAt >= failure.EnteredAt))
                {
                    // Closed by a person, it stays closed until a failure is entered after that, also one of the same day.
                    added.Add(new Todo(vehicleId, rule.Obligation, title, TodoPriority.High, failure.IssuedOn, null, TodoSource.FailedInspection));
                }
            }
        }

        return added;
    }
}
