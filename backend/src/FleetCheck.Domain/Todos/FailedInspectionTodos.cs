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
    /// <param name="applying">The obligations that apply to it now.</param>
    /// <param name="inspections">Its WoF and CoF records, in the order they were entered.</param>
    /// <param name="todos">All its to-dos from failed inspections, open and closed.</param>
    /// <param name="now">When a to-do the system closes is closed.</param>
    public static IReadOnlyList<Todo> Reconcile(
        Guid vehicleId,
        string plate,
        bool archived,
        IReadOnlyCollection<ObligationCode> applying,
        IReadOnlyList<InspectionFacts> inspections,
        IReadOnlyList<Todo> todos,
        DateTimeOffset now)
    {
        var added = new List<Todo>();
        foreach (var (rule, other) in new[] { (ComplianceRules.NzWof, ComplianceRules.NzCof), (ComplianceRules.NzCof, ComplianceRules.NzWof) })
        {
            // Its use or weight changed, so it now needs the other inspection instead: passing this one is no longer asked.
            // With neither applying (facts missing, say) the failure still stands.
            var replaced = applying.Contains(other.Obligation) && !applying.Contains(rule.Obligation);
            var ofThis = inspections.Where(i => i.Obligation == rule.Obligation).ToList();
            var open = todos.SingleOrDefault(t => t.ObligationCode == rule.Obligation && t.Status == TodoStatus.Open);

            // Those that still need a to-do: not passed on that day or later, and entered since a person last closed one.
            // The second goes by when a failure was entered, not by its date: one forgotten, or entered again after a
            // mistyped date (records are never changed), is of an earlier day than the one that was closed.
            var lastClosed = todos.Where(t => t.ObligationCode == rule.Obligation && t.ClosedByPerson).Max(t => t.CompletedAt);
            var failures = ofThis.Where(i =>
                i.Failed
                && !ofThis.Any(p => !p.Failed && p.IssuedOn >= i.IssuedOn)
                && (lastClosed is null || i.EnteredAt > lastClosed));

            // The latest of them; of two on one day, the one entered last (the sort keeps their order).
            var failure = failures.OrderBy(i => i.IssuedOn).LastOrDefault();

            if (archived || replaced)
            {
                open?.CloseBySystem(TodoStatus.Dismissed, now);
            }
            else if (failure is null)
            {
                open?.CloseBySystem(TodoStatus.Done, now);
            }
            else
            {
                var title = $"{rule.ShortName} failed on {ComplianceEngine.Format(failure.IssuedOn)} for {plate}";
                if (open is not null)
                {
                    open.Follow(title, TodoPriority.High, failure.IssuedOn, null);
                }
                else
                {
                    added.Add(new Todo(vehicleId, rule.Obligation, title, TodoPriority.High, failure.IssuedOn, null, TodoSource.FailedInspection));
                }
            }
        }

        return added;
    }
}
